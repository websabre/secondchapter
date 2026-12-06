import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../home/updates_button.dart';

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
