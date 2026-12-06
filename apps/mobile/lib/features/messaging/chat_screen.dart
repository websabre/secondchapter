import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/stores.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../shared/when.dart';
import 'messaging_screens.dart' show showReportSheet;

// Slice G (docs/ui/screens/G-chat.md). FR-50: free chat with a match. New messages arrive over SignalR; a message
// that isn't allowed explains why; one that can't be sent stays in the conversation to try again (decision 4).
// No photos here, so no secure flag: the top bar shows the first letter of the name.

/// A message of mine the server hasn't confirmed yet. The same [clientKey] is reused on retry, so it is stored once.
class _Pending {
  _Pending(this.text) : clientKey = newUuidV4(), at = DateTime.now().toUtc().toIso8601String();

  final String text;
  final String clientKey;
  final String at;
  bool failed = false;
}

class ChatScreen extends StatefulWidget {
  const ChatScreen({super.key, required this.matchId, required this.memberId, required this.name, required this.earlyChat});

  final String matchId;

  /// The other member, for Report and Block.
  final String memberId;
  final String name;

  /// Before name and phone are shared (rung 3): the safety tip is shown.
  final bool earlyChat;

  @override
  State<ChatScreen> createState() => _ChatScreenState();
}

class _ChatScreenState extends State<ChatScreen> {
  static const _pageSize = 50;

  final _text = TextEditingController();

  /// Confirmed messages, newest first, by id.
  final List<Map<String, dynamic>> _messages = [];
  final List<_Pending> _pending = [];
  StreamSubscription<Object?>? _sub;
  bool _loading = true;
  bool _loadingEarlier = false;
  bool _hasEarlier = false;
  bool _ended = false;
  Object? _error;

  /// Why the last message wasn't sent.
  String? _notice;

  @override
  void initState() {
    super.initState();
    _load();
    _sub = AppScope.read(context).realtime.events.listen((e) {
      if (e.data['matchId'] == widget.matchId) _load();
    });
  }

  @override
  void dispose() {
    _sub?.cancel();
    _text.dispose();
    super.dispose();
  }

  void _merge(List<Map<String, dynamic>> incoming) {
    final byId = {for (final m in _messages) m['id']: m};
    for (final m in incoming) {
      byId[m['id']] = m;
    }
    _messages
      ..clear()
      ..addAll(byId.values.toList()..sort((a, b) => (b['sentAt'] as String).compareTo(a['sentAt'] as String)));
  }

  /// The newest page, merged with any earlier pages already shown.
  Future<void> _load() async {
    final state = AppScope.read(context);
    setState(() => _error = null);
    try {
      final list = await state.messages(widget.matchId);
      if (!mounted) return;
      setState(() {
        final first = _messages.isEmpty;
        _merge(list);
        if (first) _hasEarlier = list.length >= _pageSize;
      });
      if (list.any((m) => m['mine'] != true && m['seenAt'] == null)) await state.markSeen(widget.matchId);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  Future<void> _loadEarlier() async {
    if (_messages.isEmpty) return;
    setState(() => _loadingEarlier = true);
    try {
      final list = await AppScope.read(context).messages(widget.matchId, before: _messages.last['sentAt'] as String);
      if (!mounted) return;
      setState(() {
        _merge(list);
        _hasEarlier = list.length >= _pageSize;
      });
    } on ApiException catch (e) {
      if (mounted) setState(() => _notice = errorMessage(AppLocalizations.of(context), e));
    } finally {
      if (mounted) setState(() => _loadingEarlier = false);
    }
  }

  Future<void> _send() async {
    final text = _text.text.trim();
    if (text.isEmpty) return;
    final p = _Pending(text);
    setState(() {
      _notice = null;
      _pending.insert(0, p);
    });
    _text.clear();
    await _deliver(p);
  }

  Future<void> _deliver(_Pending p) async {
    final l10n = AppLocalizations.of(context);
    try {
      final m = await AppScope.read(context).sendMessage(widget.matchId, p.text, clientKey: p.clientKey);
      if (!mounted) return;
      setState(() {
        _pending.remove(p);
        _merge([m]);
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        if (e.isNetwork || e.status >= 500 || e.status == 429) {
          p.failed = true; // stays in the conversation: "Not sent. Tap to try again"
          return;
        }
        _pending.remove(p);
        if (e.code == 'invalid_state') {
          _ended = true;
        } else if (e.code == 'message_blocked') {
          if (_text.text.trim().isEmpty) _text.text = p.text; // back in the box, to change
          _notice = '${label(l10n, 'blocked_${e.data['reason']}')} ${l10n.chatTextKept}';
        } else {
          if (_text.text.trim().isEmpty) _text.text = p.text;
          _notice = errorMessage(l10n, e);
        }
      });
    }
  }

  Future<void> _retry(_Pending p) async {
    setState(() => p.failed = false);
    await _deliver(p);
  }

  Future<void> _report() => showReportSheet(context, memberId: widget.memberId, matchId: widget.matchId);

  Future<void> _safetySheet() async {
    final l10n = AppLocalizations.of(context);
    final nav = Navigator.of(context);
    final choice = await showAppBottomSheet<String>(
      context,
      title: l10n.chatSafetyTitle,
      icon: Icons.shield_outlined,
      body: l10n.chatSafetyBody,
      actions: [
        Builder(
          builder: (context) => SecondaryButton(
            key: const Key('chat-report'),
            label: l10n.reportPerson(widget.name),
            icon: Icons.flag_outlined,
            onPressed: () => Navigator.of(context).pop('report'),
          ),
        ),
        Builder(
          builder: (context) => TextAction(
            key: const Key('chat-block'),
            label: l10n.blockPerson(widget.name),
            icon: Icons.block,
            destructive: true,
            onPressed: () => Navigator.of(context).pop('block'),
          ),
        ),
      ],
    );
    if (!mounted) return;
    if (choice == 'report') {
      await _report();
    } else if (choice == 'block') {
      final state = AppScope.read(context);
      if (await showConfirmDialog(context,
          title: l10n.blockTitle(widget.name),
          consequences: [l10n.blockBody],
          confirmLabel: l10n.blockButton,
          destructive: true,
          confirmKey: const Key('block-yes'))) {
        await state.block(widget.memberId);
        nav.popUntil((r) => r.isFirst); // the match is gone: back to the tabs
      }
    }
  }

  /// The conversation, bottom first (the list is reversed): pending, then messages, with a day line above each
  /// day's first message; then Show earlier and the safety tip at the far end.
  List<Widget> _conversation(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final entries = <(Map<String, dynamic>? m, _Pending? p, String at)>[
      for (final p in _pending) (null, p, p.at),
      for (final m in _messages) (m, null, m['sentAt'] as String),
    ];
    final out = <Widget>[];
    for (var i = 0; i < entries.length; i++) {
      final (m, p, at) = entries[i];
      if (p != null) {
        out.add(Padding(
          padding: const EdgeInsets.symmetric(vertical: AppSpace.xs),
          child: ChatBubble(
            key: Key('pending-${p.clientKey}'),
            text: p.text,
            mine: true,
            time: clockTime(context, p.at),
            delivery: p.failed ? Delivery.failed : Delivery.sending,
            onRetry: () => _retry(p),
          ),
        ));
      } else {
        final mine = m!['mine'] == true;
        out.add(Padding(
          key: Key('message-${m['id']}'),
          padding: const EdgeInsets.symmetric(vertical: AppSpace.xs),
          child: ChatBubble(
            text: m['text'] as String,
            mine: mine,
            time: clockTime(context, at),
            delivery: m['status'] == 'seen' ? Delivery.seen : Delivery.sent,
          ),
        ));
        // In a reversed list, what is added after a message appears above it.
        if (!mine && m['warning'] != null) {
          out.add(Padding(
            padding: const EdgeInsets.only(top: AppSpace.s),
            child: AppBanner(
              key: Key('warning-${m['id']}'),
              kind: BannerKind.warning,
              message: l10n.chatWarning,
              actionLabel: l10n.reportButton,
              onAction: _report,
            ),
          ));
        }
      }
      final older = i + 1 < entries.length ? entries[i + 1].$3 : null;
      if (older == null || localDay(older) != localDay(at)) out.add(DayDivider(label: dayLabel(context, at)));
    }
    if (_hasEarlier) {
      out.add(Padding(
        padding: const EdgeInsets.only(bottom: AppSpace.s),
        child: SecondaryButton(
          key: const Key('chat-earlier'),
          label: l10n.chatEarlier,
          busy: _loadingEarlier,
          onPressed: _loadingEarlier ? null : _loadEarlier,
        ),
      ));
    }
    if (widget.earlyChat) {
      out.add(Padding(
        padding: const EdgeInsets.only(bottom: AppSpace.s),
        child: AppBanner(key: const Key('safety-tip'), kind: BannerKind.info, message: l10n.chatSafetyTip),
      ));
    }
    return out;
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final e = _error;
    final notice = _notice;
    // Why the last message wasn't sent: at the bottom of the conversation, just above the box. Inside the list, so
    // at 200% text it scrolls instead of squeezing the screen.
    final noticeBanner = notice == null
        ? null
        : Padding(
            padding: const EdgeInsets.only(top: AppSpace.s),
            child: Semantics(
              liveRegion: true,
              child: AppBanner(
                key: const Key('chat-notice'),
                kind: BannerKind.warning,
                message: notice,
                onDismiss: () => setState(() => _notice = null),
                dismissLabel: l10n.closeButton,
              ),
            ),
          );
    final Widget body;
    if (e != null && _messages.isEmpty) {
      body = ListView(padding: const EdgeInsets.all(AppSpace.screen), children: [
        ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load),
      ]);
    } else if (_loading && _messages.isEmpty) {
      body = ListView(padding: const EdgeInsets.all(AppSpace.screen), children: const [LoadingSkeleton(rows: 4)]);
    } else if (_messages.isEmpty && _pending.isEmpty) {
      body = ListView(padding: const EdgeInsets.all(AppSpace.screen), children: [
        if (widget.earlyChat) AppBanner(key: const Key('safety-tip'), kind: BannerKind.info, message: l10n.chatSafetyTip),
        EmptyState(key: const Key('chat-empty'), icon: Icons.waving_hand_outlined, title: l10n.chatSayHello),
        ?noticeBanner,
      ]);
    } else {
      body = ListView(
        reverse: true,
        padding: const EdgeInsets.symmetric(horizontal: AppSpace.screen, vertical: AppSpace.m),
        children: [?noticeBanner, ..._conversation(context)],
      );
    }
    return Scaffold(
      backgroundColor: AppColors.bg,
      body: SafeArea(
        child: Column(
          children: [
            // Top bar: Back, the name, then Report or block. At 200% text the button wraps to a second line instead
            // of overflowing.
            Padding(
              padding: const EdgeInsets.fromLTRB(AppSpace.xs, AppSpace.xs, AppSpace.s, AppSpace.xs),
              child: Wrap(
                alignment: WrapAlignment.spaceBetween,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      BackButton(onPressed: () => Navigator.of(context).maybePop()),
                      InitialAvatar(name: widget.name),
                      const SizedBox(width: AppSpace.s),
                      Semantics(header: true, child: Text(widget.name, style: Theme.of(context).textTheme.titleLarge)),
                    ],
                  ),
                  Wrap(
                    alignment: WrapAlignment.end,
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                      // No language button here: it is on the match screen, one step back, and at 200% text a third
                      // line of top bar would leave little room for the conversation.
                      TextAction(key: const Key('chat-safety'), label: l10n.chatSafetyButton, icon: Icons.shield_outlined, onPressed: _safetySheet),
                    ],
                  ),
                ],
              ),
            ),
            const Divider(height: AppSize.hairline, color: AppColors.divider),
            Expanded(child: body),
            if (_ended)
              Padding(
                padding: const EdgeInsets.all(AppSpace.screen),
                child: AppBanner(key: const Key('chat-ended'), kind: BannerKind.info, title: l10n.matchEndedTitle, message: l10n.matchEndedBody),
              )
            else
              ChatComposer(
                controller: _text,
                hint: l10n.chatHint,
                sendLabel: l10n.sendButton,
                fieldKey: const Key('chat-input'),
                sendKey: const Key('chat-send'),
                onSend: _send,
              ),
          ],
        ),
      ),
    );
  }
}
