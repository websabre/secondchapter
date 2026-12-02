import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/secure_window.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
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

/// FR-30: today's curated suggestions as text cards (no photo until you both say yes).
class TodayScreen extends StatefulWidget {
  const TodayScreen({super.key});

  @override
  State<TodayScreen> createState() => _TodayScreenState();
}

class _TodayScreenState extends State<TodayScreen> {
  List<Map<String, dynamic>>? _cards;
  Object? _error;
  String? _notice;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    try {
      final cards = await AppScope.read(context).today();
      if (mounted) setState(() => _cards = cards);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  Future<void> _act(Map<String, dynamic> card, bool like) async {
    final state = AppScope.read(context);
    final l10n = AppLocalizations.of(context);
    final id = card['memberId'] as String;
    try {
      String? notice;
      if (like) {
        notice = await state.like(id) == 'matched' ? l10n.matchedMessage : l10n.likeSent;
      } else {
        await state.pass(id);
      }
      if (mounted) {
        setState(() {
          _cards!.remove(card);
          _notice = notice;
        });
      }
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final needsBadge = _error is ApiException && (_error as ApiException).code == 'verification_required';
    return StepScaffold(
      title: l10n.todayTitle,
      children: [
        Align(
          alignment: Alignment.centerLeft,
          child: OutlinedButton.icon(
            key: const Key('open-filters'),
            icon: const Icon(Icons.tune, semanticLabel: ''),
            label: Text(l10n.filtersButton),
            onPressed: () async {
              await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const FiltersScreen()));
              setState(() => _cards = null);
              _load();
            },
          ),
        ),
        const SizedBox(height: 16),
        if (_notice != null) Text(_notice!, key: const Key('today-notice'), style: Theme.of(context).textTheme.titleLarge),
        if (needsBadge) Text(l10n.todayNeedsVerification, key: const Key('needs-badge'))
        else if (_error != null) ErrorText(errorMessage(l10n, _error!))
        else if (_cards == null) const Center(child: CircularProgressIndicator())
        else if (_cards!.isEmpty) Text(l10n.todayEmpty, key: const Key('today-empty'))
        else
          for (final card in List.of(_cards!))
            Card(
              key: Key('card-${card['memberId']}'),
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  ProfileCardView(card: card),
                  const SizedBox(height: 12),
                  FilledButton(key: Key('like-${card['memberId']}'), onPressed: () => _act(card, true), child: Text(l10n.likeButton)),
                  const SizedBox(height: 8),
                  OutlinedButton(key: Key('pass-${card['memberId']}'), onPressed: () => _act(card, false), child: Text(l10n.passButton)),
                ]),
              ),
            ),
      ],
    );
  }
}

class FiltersScreen extends StatefulWidget {
  const FiltersScreen({super.key});

  @override
  State<FiltersScreen> createState() => _FiltersScreenState();
}

class _FiltersScreenState extends State<FiltersScreen> {
  Map<String, dynamic>? _f;
  Object? _error;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    final state = AppScope.read(context);
    Future.wait([state.filters(), if (state.cities.isEmpty) state.loadProfile()]).then((r) {
      if (mounted) setState(() => _f = Map.of(r[0] as Map<String, dynamic>));
    }, onError: (Object e) {
      if (mounted) setState(() => _error = e);
    });
  }

  Future<void> _save() async {
    setState(() => _busy = true);
    final nav = Navigator.of(context);
    try {
      await AppScope.read(context).saveFilters({
        'city': _f!['city'], 'radiusKm': _f!['radiusKm'], 'ageMin': _f!['ageMin'], 'ageMax': _f!['ageMax'],
        'languages': _f!['languages'], 'children': _f!['children'], 'community': _f!['community'],
      });
      nav.pop();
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
    final f = _f;
    return StepScaffold(
      title: l10n.filtersTitle,
      body: l10n.filtersStateNote,
      onBack: () => Navigator.of(context).maybePop(),
      bottom: BusyButton(key: const Key('save-filters'), label: l10n.saveButton, busy: _busy || f == null, onPressed: _save),
      children: [
        if (f == null && _error == null) const Center(child: CircularProgressIndicator()),
        if (f != null) ...[
          DropdownButtonFormField<String>(
            key: const Key('filter-city'),
            initialValue: f['city'] as String,
            isExpanded: true,
            decoration: InputDecoration(labelText: l10n.cityLabel),
            items: [for (final c in state.cities) DropdownMenuItem(value: c['code'] as String, child: Text(c['name'] as String))],
            onChanged: (v) => setState(() => f['city'] = v),
          ),
          const SizedBox(height: 16),
          Text(l10n.radiusLabel, style: Theme.of(context).textTheme.titleLarge),
          Wrap(spacing: 8, children: [
            for (final km in [25, 50, 100, 200])
              ChoiceChip(key: Key('radius-$km'), label: Text(l10n.radiusKm(km)), selected: f['radiusKm'] == km, onSelected: (_) => setState(() => f['radiusKm'] = km)),
          ]),
          const SizedBox(height: 16),
          Text(l10n.ageBandLabel(f['ageMin'] as int, f['ageMax'] as int), style: Theme.of(context).textTheme.titleLarge),
          RangeSlider(
            key: const Key('age-band'),
            min: 18,
            max: 80,
            divisions: 62,
            values: RangeValues((f['ageMin'] as int).toDouble(), (f['ageMax'] as int).toDouble()),
            labels: RangeLabels('${f['ageMin']}', '${f['ageMax']}'),
            onChanged: (v) => setState(() {
              f['ageMin'] = v.start.round();
              f['ageMax'] = v.end.round();
            }),
          ),
          const SizedBox(height: 16),
          Text(l10n.childrenFilterLabel, style: Theme.of(context).textTheme.titleLarge),
          RadioGroup<String>(
            groupValue: f['children'] as String,
            onChanged: (v) => setState(() => f['children'] = v),
            child: Column(children: [
              for (final c in ['any', 'no_children', 'has_children']) RadioListTile<String>(key: Key('children-$c'), title: Text(label(l10n, 'children_$c')), value: c),
            ]),
          ),
        ],
        ErrorText(_error == null ? null : errorMessage(l10n, _error!)),
      ],
    );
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
