import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/secure_window.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../home/updates_button.dart';
import '../messaging/messaging_screens.dart';

/// A profile as the API projects it for the current rung (see ProfileProjection on the server).
class ProfileCardView extends StatelessWidget {
  const ProfileCardView({super.key, required this.card, this.showActivity = true});

  final Map<String, dynamic> card;
  final bool showActivity;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final fields = (card['fields'] as List<dynamic>).cast<Map<String, dynamic>>();
    final lastActive = card['lastActiveAt'] == null ? null : DateTime.parse(card['lastActiveAt'] as String);
    final days = lastActive == null ? null : DateTime.now().toUtc().difference(lastActive).inDays;
    final rate = card['replyRatePercent'] as int?;
    String fieldValue(Map<String, dynamic> f) {
      if (f['field'] == 'one_line') return f['value'] as String;
      if (f['values'] != null) return (f['values'] as List<dynamic>).map((v) => label(l10n, 'v_$v')).join(', ');
      return label(l10n, f['field'] == 'children' ? 'v_children_${f['value']}' : 'v_${f['value']}');
    }

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Row(children: [
        Expanded(
          child: Text(
            [card['firstName'], if (card['familyName'] != null) card['familyName']].join(' '),
            style: theme.textTheme.headlineMedium,
          ),
        ),
        if (card['verified'] == true) Icon(Icons.verified, color: theme.colorScheme.primary, semanticLabel: l10n.badgeVerified),
      ]),
      Text([if (card['age'] != null) l10n.ageYears(card['age'] as int), if (card['city'] != null) card['city']].join(' · '), style: theme.textTheme.bodyLarge),
      if (card['phone'] != null) Text('${l10n.phoneLabelShort}: ${card['phone']}', key: const Key('other-phone'), style: theme.textTheme.titleLarge),
      if (showActivity && days != null)
        Text('${days == 0 ? l10n.activeToday : l10n.activeDaysAgo(days)} · ${rate == null ? l10n.replyRateNew : l10n.replyRate(rate)}'),
      const SizedBox(height: 12),
      for (final f in fields)
        Padding(
          padding: const EdgeInsets.only(bottom: 6),
          child: f['field'] == 'one_line'
              ? Text('"${fieldValue(f)}"', style: theme.textTheme.bodyLarge?.copyWith(fontStyle: FontStyle.italic))
              : Text('${label(l10n, 'q_${f['field']}')}: ${fieldValue(f)}'),
        ),
    ]);
  }
}

/// FR-51: every like and number request with its status and history.
class RequestsScreen extends StatefulWidget {
  const RequestsScreen({super.key});

  @override
  State<RequestsScreen> createState() => _RequestsScreenState();
}

class _RequestsScreenState extends State<RequestsScreen> {
  String _direction = 'received';
  List<Map<String, dynamic>>? _items;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final items = await AppScope.read(context).requests(_direction);
    if (mounted) setState(() => _items = items);
  }

  String _when(String? iso) {
    if (iso == null) return '';
    final t = DateTime.parse(iso).toLocal();
    return '${t.day}/${t.month}/${t.year} ${t.hour.toString().padLeft(2, '0')}:${t.minute.toString().padLeft(2, '0')}';
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.of(context);
    return StepScaffold(
      title: l10n.requestsTitle,
      topActions: const [UpdatesButton(), LanguageButton()],
      wrapActions: true,
      children: [
        SegmentedButton<String>(
          segments: [
            ButtonSegment(value: 'received', label: Text(l10n.receivedTab, key: const Key('tab-received'))),
            ButtonSegment(value: 'sent', label: Text(l10n.sentTab, key: const Key('tab-sent'))),
          ],
          selected: {_direction},
          onSelectionChanged: (s) {
            setState(() {
              _direction = s.first;
              _items = null;
            });
            _load();
          },
        ),
        const SizedBox(height: 16),
        if (_items == null) const Center(child: CircularProgressIndicator())
        else if (_items!.isEmpty) Text(l10n.requestsEmpty)
        else
          for (final r in _items!)
            Card(
              key: Key('request-${r['id']}'),
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Text('${label(l10n, 'kind_${r['kind']}')} · ${(r['other'] as Map<String, dynamic>?)?['firstName'] ?? ''}', style: Theme.of(context).textTheme.titleLarge),
                  Text(label(l10n, 'rstatus_${r['status']}'), key: Key('status-${r['id']}'), style: Theme.of(context).textTheme.bodyLarge?.copyWith(fontWeight: FontWeight.w700)),
                  Text(l10n.historySent(_when(r['sentAt'] as String?))),
                  if (r['seenAt'] != null) Text(l10n.historySeen(_when(r['seenAt'] as String?))),
                  if (r['respondedAt'] != null) Text(l10n.historyAnswered(_when(r['respondedAt'] as String?))),
                  if (r['direction'] == 'received' && (r['status'] == 'sent' || r['status'] == 'seen')) ...[
                    const SizedBox(height: 12),
                    FilledButton(
                      key: Key('accept-${r['id']}'),
                      onPressed: () async {
                        await state.answerRequest(r['id'] as String, true);
                        _load();
                      },
                      child: Text(l10n.acceptButton),
                    ),
                    const SizedBox(height: 8),
                    OutlinedButton(
                      key: Key('decline-${r['id']}'),
                      onPressed: () async {
                        await state.answerRequest(r['id'] as String, false);
                        _load();
                      },
                      child: Text(l10n.declineButton),
                    ),
                  ],
                ]),
              ),
            ),
      ],
    );
  }
}

class MatchesScreen extends StatefulWidget {
  const MatchesScreen({super.key});

  @override
  State<MatchesScreen> createState() => _MatchesScreenState();
}

class _MatchesScreenState extends State<MatchesScreen> {
  List<Map<String, dynamic>>? _items;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final items = await AppScope.read(context).matches();
    if (mounted) setState(() => _items = items);
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return StepScaffold(
      title: l10n.matchesTitle,
      topActions: const [UpdatesButton(), LanguageButton()],
      wrapActions: true,
      children: [
        if (_items == null) const Center(child: CircularProgressIndicator())
        else if (_items!.isEmpty) Text(l10n.matchesEmpty)
        else
          for (final m in _items!)
            Card(
              child: ListTile(
                key: Key('match-${m['id']}'),
                minVerticalPadding: 16,
                title: Text((m['other'] as Map<String, dynamic>?)?['firstName'] as String? ?? '', style: Theme.of(context).textTheme.titleLarge),
                subtitle: Text([
                  label(l10n, 'rungName_${m['openRung']}'),
                  if ((m['theyAskedFor'] as List<dynamic>).isNotEmpty) l10n.asksToShare,
                ].join(' · ')),
                trailing: const Icon(Icons.chevron_right, semanticLabel: ''),
                onTap: () async {
                  await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => MatchScreen(matchId: m['id'] as String)));
                  _load();
                },
              ),
            ),
      ],
    );
  }
}

/// One match: photos at the open rung, the card, and the Reveal Ladder (FR-40). Photos: FLAG_SECURE (FR-41).
class MatchScreen extends StatefulWidget {
  const MatchScreen({super.key, required this.matchId});

  final String matchId;

  @override
  State<MatchScreen> createState() => _MatchScreenState();
}

class _MatchScreenState extends State<MatchScreen> {
  Map<String, dynamic>? _m;
  Object? _error;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _run(() => AppScope.read(context).match(widget.matchId));
  }

  Future<void> _run(Future<Map<String, dynamic>> Function() action) async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final m = await action();
      if (mounted) setState(() => _m = m);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final m = _m;
    final other = m?['other'] as Map<String, dynamic>?;
    final photos = ((other?['photos'] as List<dynamic>?) ?? const []).cast<Map<String, dynamic>>();
    final nav = Navigator.of(context);

    return SecureScreen(
      child: StepScaffold(
        title: other?['firstName'] as String? ?? '',
        onBack: () => nav.maybePop(),
        children: [
          if (m == null && _error == null) const Center(child: CircularProgressIndicator()),
          ErrorText(_error == null ? null : errorMessage(l10n, _error!)),
          if (other != null) ...[
            if (photos.isNotEmpty)
              SizedBox(
                height: 280,
                child: ListView(scrollDirection: Axis.horizontal, children: [
                  for (final p in photos)
                    Padding(
                      padding: const EdgeInsets.only(right: 8),
                      child: AspectRatio(
                        aspectRatio: 4 / 5,
                        child: Builder(builder: (_) {
                          final (url, headers) = state.memberPhoto(other['memberId'] as String, p['id'] as String, p['variant'] as String);
                          return Image.network(url, key: Key('photo-${p['variant']}'), headers: headers, fit: BoxFit.cover, semanticLabel: '',
                              errorBuilder: (_, _, _) => const ColoredBox(color: Color(0xFFE0E0E0)));
                        }),
                      ),
                    ),
                ]),
              ),
            const SizedBox(height: 16),
            FilledButton.icon(
              key: const Key('open-chat'),
              icon: const Icon(Icons.chat_bubble_outline, semanticLabel: ''),
              label: Text(l10n.chatButton),
              onPressed: () => nav.push(MaterialPageRoute<void>(builder: (_) => ChatScreen(
                    matchId: widget.matchId, name: other['firstName'] as String, earlyChat: (m!['openRung'] as int) < 3))),
            ),
            const SizedBox(height: 16),
            ProfileCardView(card: other, showActivity: false),
            const Divider(height: 32),
            Text(l10n.ladderTitle, style: Theme.of(context).textTheme.titleLarge),
            for (final r in (m!['ladder'] as List<dynamic>).cast<Map<String, dynamic>>())
              Card(
                key: Key('rung-${r['rung']}'),
                child: Padding(
                  padding: const EdgeInsets.all(12),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    Text(label(l10n, 'rungName_${r['rung']}'), style: Theme.of(context).textTheme.titleLarge),
                    Text(r['open'] == true
                        ? l10n.rungOpen
                        : r['iAgreed'] == true
                            ? l10n.rungWaitingThem
                            : r['theyAgreed'] == true
                                ? l10n.rungTheyAsked
                                : l10n.rungClosed),
                    if (r['open'] != true && r['iAgreed'] != true && (r['rung'] as int) <= (m['openRung'] as int) + 1)
                      FilledButton(
                        key: Key('agree-${r['rung']}'),
                        onPressed: _busy ? null : () => _run(() => state.agreeRung(widget.matchId, r['rung'] as int)),
                        child: Text(r['theyAgreed'] == true ? l10n.agreeButton : l10n.shareButton),
                      ),
                    if (r['iAgreed'] == true)
                      OutlinedButton(
                        key: Key('withdraw-${r['rung']}'),
                        onPressed: _busy ? null : () => _run(() => state.withdrawRung(widget.matchId, r['rung'] as int)),
                        child: Text(l10n.stopSharingButton),
                      ),
                  ]),
                ),
              ),
            const SizedBox(height: 24),
            OutlinedButton(
              key: const Key('close-match'),
              onPressed: () async {
                await state.closeMatch(widget.matchId);
                nav.pop();
              },
              child: Text(l10n.closeMatchButton),
            ),
            TextButton(
              key: const Key('report'),
              onPressed: () async {
                if (await showReportSheet(context, memberId: other['memberId'] as String, matchId: widget.matchId)) nav.pop();
              },
              child: Text(l10n.reportButton),
            ),
            TextButton(
              key: const Key('block'),
              style: TextButton.styleFrom(foregroundColor: Theme.of(context).colorScheme.error),
              onPressed: () async {
                final yes = await showDialog<bool>(
                  context: context,
                  builder: (d) => AlertDialog(
                    content: Text(l10n.blockConfirm),
                    actions: [
                      TextButton(onPressed: () => Navigator.pop(d, false), child: Text(l10n.cancelButton)),
                      FilledButton(key: const Key('block-yes'), onPressed: () => Navigator.pop(d, true), child: Text(l10n.blockButton)),
                    ],
                  ),
                );
                if (yes == true) {
                  await state.block(other['memberId'] as String);
                  nav.pop();
                }
              },
              child: Text(l10n.blockButton),
            ),
          ],
        ],
      ),
    );
  }
}
