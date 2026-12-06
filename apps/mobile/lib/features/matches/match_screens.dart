import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/secure_window.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../home/updates_button.dart';
import '../messaging/messaging_screens.dart';
import '../shared/answers.dart';

// Slice E screens (docs/ui/screens/E-matches.md): the Chats tab and one match with its Reveal Ladder.

/// "14:05" today, "Yesterday", otherwise a short date, in the member's language.
String chatTime(BuildContext context, String? iso) {
  if (iso == null) return '';
  final t = DateTime.parse(iso).toLocal();
  final now = DateTime.now();
  final today = DateTime(now.year, now.month, now.day);
  final day = DateTime(t.year, t.month, t.day);
  final material = MaterialLocalizations.of(context);
  if (day == today) return material.formatTimeOfDay(TimeOfDay.fromDateTime(t), alwaysUse24HourFormat: MediaQuery.of(context).alwaysUse24HourFormat);
  if (today.difference(day).inDays == 1) return AppLocalizations.of(context).timeYesterday;
  return material.formatShortMonthDay(t);
}

/// E1: every mutual match, with its newest message, the unread count and whether they asked to share more.
class ChatsScreen extends StatefulWidget {
  const ChatsScreen({super.key, this.onOpenSuggestions});

  /// Switches the bottom bar to Suggestions, from the empty state.
  final VoidCallback? onOpenSuggestions;

  @override
  State<ChatsScreen> createState() => _ChatsScreenState();
}

class _ChatsScreenState extends State<ChatsScreen> {
  List<Map<String, dynamic>>? _items;
  Object? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final items = await AppScope.read(context).matches();
      if (mounted) setState(() => _items = items);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final e = _error;
    final List<Widget> content;
    if (e != null) {
      content = [ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)];
    } else if (_items == null) {
      content = const [LoadingSkeleton(rows: 3)];
    } else if (_items!.isEmpty) {
      content = [
        EmptyState(
          key: const Key('chats-empty'),
          icon: Icons.chat_bubble_outline,
          title: l10n.chatsEmptyTitle,
          body: l10n.matchesEmpty,
          actionLabel: widget.onOpenSuggestions == null ? null : l10n.seeSuggestionsButton,
          onAction: widget.onOpenSuggestions,
        ),
      ];
    } else {
      content = [
        for (final m in _items!)
          Builder(builder: (context) {
            final other = m['other'] as Map<String, dynamic>?;
            final last = m['lastMessage'] as Map<String, dynamic>?;
            final unread = m['unread'] as int? ?? 0;
            final asked = (m['theyAskedFor'] as List<dynamic>? ?? const []).isNotEmpty;
            return ChatRow(
              key: Key('match-${m['id']}'),
              name: other?['firstName'] as String? ?? '',
              time: last == null ? null : chatTime(context, last['sentAt'] as String?),
              preview: last == null
                  ? l10n.chatSayHello
                  : last['mine'] == true
                      ? l10n.chatYou(last['text'] as String)
                      : last['text'] as String,
              note: asked ? l10n.asksToShare : null,
              unread: unread,
              unreadLabel: l10n.unreadCount(unread),
              onTap: () async {
                await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => MatchScreen(matchId: m['id'] as String)));
                _load();
              },
            );
          }),
      ];
    }
    return StepPage(
      title: l10n.matchesTitle,
      body: l10n.chatsBody,
      topActions: const [UpdatesButton(), LanguageButton()],
      wrapActions: true,
      children: content,
    );
  }
}

/// E2 and E3: one match, their card at the step you have both opened, and the Reveal Ladder (FR-40). Photos:
/// FLAG_SECURE (FR-41).
class MatchScreen extends StatefulWidget {
  const MatchScreen({super.key, required this.matchId});

  final String matchId;

  @override
  State<MatchScreen> createState() => _MatchScreenState();
}

class _MatchScreenState extends State<MatchScreen> {
  Map<String, dynamic>? _m;
  Object? _error;
  int? _busyRung;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final m = await AppScope.read(context).match(widget.matchId);
      if (mounted) setState(() => _m = m);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  Future<void> _rung(int rung, Future<Map<String, dynamic>> Function() action) async {
    setState(() => _busyRung = rung);
    try {
      final m = await action();
      if (mounted) setState(() => _m = m);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busyRung = null);
    }
  }

  Future<void> _stopSharing(int rung, bool open, String name) async {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.read(context);
    // An open step is visible to them: say what stopping does first. A step only I agreed to closes quietly.
    if (open &&
        !await showConfirmDialog(
          context,
          title: l10n.stopSharingTitle(label(l10n, 'rungName_$rung')),
          consequences: [l10n.stopSharingBody(name)],
          confirmLabel: l10n.stopSharingButton,
          destructive: true,
        )) {
      return;
    }
    await _rung(rung, () => state.withdrawRung(widget.matchId, rung));
  }

  Future<void> _end(String name) async {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.read(context);
    final nav = Navigator.of(context);
    if (await showConfirmDialog(context,
        title: l10n.endMatchTitle(name), consequences: [l10n.endMatchBody], confirmLabel: l10n.closeMatchButton, destructive: true)) {
      await state.closeMatch(widget.matchId);
      nav.pop();
    }
  }

  Future<void> _block(String memberId, String name) async {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.read(context);
    final nav = Navigator.of(context);
    if (await showConfirmDialog(context,
        title: l10n.blockTitle(name),
        consequences: [l10n.blockBody],
        confirmLabel: l10n.blockButton,
        destructive: true,
        confirmKey: const Key('block-yes'))) {
      await state.block(memberId);
      nav.pop();
    }
  }

  List<Widget> _ladder(AppLocalizations l10n, Map<String, dynamic> m, String name) {
    final open = m['openRung'] as int;
    final steps = (m['ladder'] as List<dynamic>).cast<Map<String, dynamic>>()..sort((a, b) => (a['rung'] as int).compareTo(b['rung'] as int));
    final state = AppScope.read(context);
    return [
      Semantics(header: true, child: Text(l10n.ladderTitle, style: Theme.of(context).textTheme.titleLarge)),
      const SizedBox(height: AppSpace.s),
      Text(l10n.ladderBody, style: Theme.of(context).textTheme.bodyLarge),
      const SizedBox(height: AppSpace.l),
      RungIndicator(current: open),
      const SizedBox(height: AppSpace.l),
      for (final r in steps)
        Builder(builder: (context) {
          final n = r['rung'] as int;
          final isOpen = r['open'] == true;
          final iAgreed = r['iAgreed'] == true;
          final theyAgreed = r['theyAgreed'] == true;
          final reachable = n <= open + 1;
          final ladderState = isOpen
              ? LadderState.open
              : iAgreed
                  ? LadderState.waitingThem
                  : !reachable
                      ? LadderState.later
                      : theyAgreed
                          ? LadderState.theyAsked
                          : LadderState.closed;
          final stateLabel = switch (ladderState) {
            LadderState.open => l10n.rungOpen,
            LadderState.waitingThem => l10n.rungWaitingThem,
            LadderState.theyAsked => l10n.rungTheyAsked,
            LadderState.closed => l10n.rungClosed,
            LadderState.later => l10n.rungLater(label(l10n, 'rungName_${n - 1}')),
          };
          final busy = _busyRung == n;
          final Widget? action = switch (ladderState) {
            LadderState.open || LadderState.waitingThem => Align(
                alignment: AlignmentDirectional.centerStart,
                child: TextAction(
                  key: Key('withdraw-$n'),
                  label: l10n.stopSharingButton,
                  icon: Icons.visibility_off_outlined,
                  destructive: true,
                  onPressed: _busyRung != null ? null : () => _stopSharing(n, isOpen, name),
                ),
              ),
            LadderState.closed || LadderState.theyAsked => SecondaryButton(
                key: Key('agree-$n'),
                label: theyAgreed ? l10n.agreeButton : l10n.shareButton,
                busy: busy,
                onPressed: _busyRung != null ? null : () => _rung(n, () => state.agreeRung(widget.matchId, n)),
              ),
            LadderState.later => null,
          };
          return LadderStep(
            key: Key('rung-$n'),
            number: n,
            name: label(l10n, 'rungName_$n'),
            shows: label(l10n, 'ladderWhat_$n'),
            state: ladderState,
            stateLabel: stateLabel,
            action: action,
          );
        }),
    ];
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final nav = Navigator.of(context);
    final m = _m;
    final other = m?['other'] as Map<String, dynamic>?;
    final name = other?['firstName'] as String? ?? '';
    final e = _error;

    final List<Widget> content;
    if (e != null && m == null) {
      content = [ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)];
    } else if (m == null) {
      content = const [LoadingSkeleton(shape: SkeletonShape.card, rows: 1)];
    } else if (other == null) {
      content = [EmptyState(key: const Key('match-ended'), icon: Icons.do_not_disturb_on_outlined, title: l10n.matchEndedTitle, body: l10n.matchEndedBody)];
    } else {
      final memberId = other['memberId'] as String;
      final photos = ((other['photos'] as List<dynamic>?) ?? const []).cast<Map<String, dynamic>>();
      ImageProvider image(Map<String, dynamic> p) {
        final (url, headers) = state.memberPhoto(memberId, p['id'] as String, p['variant'] as String);
        return NetworkImage(url, headers: headers);
      }

      // A match has the blurred step open at least. With no photo uploaded, the plain placeholder shows, not the
      // "appears when you both say yes" caption.
      final first = photos.firstOrNull;
      final reveal = first == null || first['variant'] == 'clear' ? PhotoReveal.clear : PhotoReveal.blurred;
      content = [
        if (e != null) ...[
          Semantics(liveRegion: true, child: AppBanner(key: const Key('error'), kind: BannerKind.error, message: errorMessage(l10n, e))),
          const SizedBox(height: AppSpace.l),
        ],
        ProfileCard(
          key: const Key('match-card'),
          photoKey: first == null ? null : Key('photo-${first['variant']}'),
          name: name,
          age: other['age'] as int? ?? 0,
          city: other['city'] as String? ?? '',
          reveal: reveal,
          image: first == null ? null : image(first),
          verified: other['verified'] as bool? ?? false,
          activeDaysAgo: daysSince(other['lastActiveAt'] as String?),
          replyRate: other['replyRatePercent'] as int?,
          oneLine: oneLineOf(other),
        ),
        if (photos.length > 1) ...[
          const SizedBox(height: AppSpace.m),
          SizedBox(
            height: 160,
            child: ListView.separated(
              scrollDirection: Axis.horizontal,
              itemCount: photos.length - 1,
              separatorBuilder: (_, _) => const SizedBox(width: AppSpace.s),
              itemBuilder: (_, i) => SizedBox(
                width: 128,
                child: PhotoTile(
                  reveal: photos[i + 1]['variant'] == 'clear' ? PhotoReveal.clear : PhotoReveal.blurred,
                  name: name,
                  image: image(photos[i + 1]),
                ),
              ),
            ),
          ),
        ],
        const SizedBox(height: AppSpace.xl),
        Semantics(header: true, child: Text(l10n.matchSharesTitle(name), key: const Key('match-shares'), style: text.titleLarge)),
        const SizedBox(height: AppSpace.s),
        for (final f in answerFields(other)) FieldRow(label: label(l10n, 'q_${f['field']}'), value: fieldText(l10n, f)),
        if (other['familyName'] != null) FieldRow(label: l10n.previewFamilyName, value: other['familyName'] as String),
        if (other['phone'] != null) FieldRow(key: const Key('other-phone'), label: l10n.previewPhone, value: other['phone'] as String),
        if ((other['community'] as String?)?.isNotEmpty ?? false) FieldRow(label: l10n.previewCommunity, value: other['community'] as String),
        const SizedBox(height: AppSpace.xl),
        ..._ladder(l10n, m, name),
        const SizedBox(height: AppSpace.l),
        const Divider(),
        Wrap(
          spacing: AppSpace.s,
          children: [
            TextAction(key: const Key('close-match'), label: l10n.closeMatchButton, icon: Icons.logout, onPressed: () => _end(name)),
            TextAction(
              key: const Key('report'),
              label: l10n.reportButton,
              icon: Icons.flag_outlined,
              onPressed: () async {
                if (await showReportSheet(context, memberId: memberId, matchId: widget.matchId)) nav.pop();
              },
            ),
            TextAction(key: const Key('block'), label: l10n.blockButton, icon: Icons.block, destructive: true, onPressed: () => _block(memberId, name)),
          ],
        ),
      ];
    }

    return SecureScreen(
      child: StepPage(
        title: name,
        onBack: () => nav.maybePop(),
        topActions: const [LanguageButton()],
        primary: other == null
            ? null
            : PrimaryButton(
                key: const Key('open-chat'),
                label: l10n.chatButton,
                icon: Icons.chat_bubble_outline,
                onPressed: () => nav.push(MaterialPageRoute<void>(
                    builder: (_) => ChatScreen(matchId: widget.matchId, name: name, earlyChat: (m!['openRung'] as int) < 3))),
              ),
        children: content,
      ),
    );
  }
}
