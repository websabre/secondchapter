import '../billing/plan_screen.dart';
import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../matches/match_screens.dart';
import '../requests/requests_screen.dart';
import '../profile/profile_screens.dart';
import '../verification/verification_flow.dart';

/// FR-50: free chat with a match. New messages arrive over SignalR; blocked messages explain why.
class ChatScreen extends StatefulWidget {
  const ChatScreen({super.key, required this.matchId, required this.name, required this.earlyChat});

  final String matchId;
  final String name;

  /// Before name and phone are shared (rung 3): the safety tip is shown.
  final bool earlyChat;

  @override
  State<ChatScreen> createState() => _ChatScreenState();
}

class _ChatScreenState extends State<ChatScreen> {
  final _text = TextEditingController();
  List<Map<String, dynamic>> _messages = [];
  StreamSubscription<Object?>? _sub;
  String? _notice;
  bool _sending = false;

  @override
  void initState() {
    super.initState();
    final state = AppScope.read(context);
    _load();
    _sub = state.realtime.events.listen((e) {
      if (e.data['matchId'] == widget.matchId) _load();
    });
  }

  @override
  void dispose() {
    _sub?.cancel();
    _text.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final state = AppScope.read(context);
    final list = await state.messages(widget.matchId);
    if (!mounted) return;
    setState(() => _messages = list);
    if (list.any((m) => m['mine'] != true && m['seenAt'] == null)) await state.markSeen(widget.matchId);
  }

  Future<void> _send() async {
    final text = _text.text.trim();
    if (text.isEmpty) return;
    final l10n = AppLocalizations.of(context);
    setState(() {
      _sending = true;
      _notice = null;
    });
    try {
      await AppScope.read(context).sendMessage(widget.matchId, text);
      _text.clear();
      await _load();
    } on ApiException catch (e) {
      if (mounted) {
        setState(() => _notice = e.code == 'message_blocked' ? label(l10n, 'blocked_${e.data['reason']}') : errorMessage(l10n, e));
      }
    } finally {
      if (mounted) setState(() => _sending = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(widget.name), actions: const [LanguageButton()]),
      body: SafeArea(
        child: Column(children: [
          Expanded(
            child: ListView(
              reverse: true,
              padding: const EdgeInsets.all(16),
              children: [
                for (final m in _messages)
                  Align(
                    alignment: m['mine'] == true ? Alignment.centerRight : Alignment.centerLeft,
                    child: Container(
                      margin: const EdgeInsets.symmetric(vertical: 6),
                      padding: const EdgeInsets.all(12),
                      constraints: const BoxConstraints(maxWidth: 320),
                      decoration: BoxDecoration(
                        color: m['mine'] == true ? theme.colorScheme.primaryContainer : theme.colorScheme.surfaceContainerHighest,
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        if (m['warning'] != null)
                          Text(l10n.beCareful, key: Key('warning-${m['id']}'), style: TextStyle(color: theme.colorScheme.error, fontWeight: FontWeight.w700)),
                        Text(m['text'] as String, style: theme.textTheme.bodyLarge),
                        if (m['mine'] == true) Text(m['status'] == 'seen' ? l10n.msgSeen : l10n.msgSent, style: theme.textTheme.bodySmall),
                      ]),
                    ),
                  ),
                // At the far (oldest) end of the reversed list, so at 200% text it scrolls away instead of
                // squeezing the conversation.
                if (widget.earlyChat)
                  Container(
                    width: double.infinity,
                    margin: const EdgeInsets.only(bottom: 8),
                    color: theme.colorScheme.secondaryContainer,
                    padding: const EdgeInsets.all(12),
                    child: Text(l10n.chatSafetyTip, key: const Key('safety-tip')),
                  ),
              ],
            ),
          ),
          if (_notice != null)
            Padding(padding: const EdgeInsets.symmetric(horizontal: 16), child: Text(_notice!, key: const Key('chat-notice'), style: TextStyle(color: theme.colorScheme.error))),
          Padding(
            padding: const EdgeInsets.all(12),
            child: Row(children: [
              Expanded(
                child: TextField(key: const Key('chat-input'), controller: _text, minLines: 1, maxLines: 4, maxLength: 2000,
                    decoration: InputDecoration(hintText: l10n.chatHint, counterText: '')),
              ),
              const SizedBox(width: 8),
              FilledButton(key: const Key('chat-send'), onPressed: _sending ? null : _send, child: Text(l10n.sendButton)),
            ]),
          ),
        ]),
      ),
    );
  }
}

/// FR-52: every notification opens the item it is about.
class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key});

  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  List<Map<String, dynamic>>? _items;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final items = await AppScope.read(context).notifications();
    if (mounted) setState(() => _items = items);
  }

  Future<void> _open(Map<String, dynamic> n) async {
    final state = AppScope.read(context);
    final nav = Navigator.of(context);
    if (n['read'] != true) await state.markNotificationRead(n['id'] as String);
    final id = n['targetId'] as String;
    final Widget screen = switch (n['targetType']) {
      'match' => MatchScreen(matchId: id),
      'request' => RequestsScreen(onBack: () => nav.maybePop()),
      'verification' => const VerificationFlow(),
      'photo' => const PhotosScreen(),
      'report' => const MyReportsScreen(),
      'ticket' => TicketScreen(ticketId: id),
      'plan' => const PlanScreen(),
      _ => const NotificationsScreen(),
    };
    if (n['targetType'] == 'verification') state.verification = null;
    if (n['targetType'] == 'photo') await state.loadProfile();
    await nav.push(MaterialPageRoute<void>(builder: (_) => screen));
    _load();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return StepScaffold(
      title: l10n.notificationsTitle,
      onBack: () => Navigator.of(context).maybePop(),
      children: [
        if (_items == null) const Center(child: CircularProgressIndicator())
        else if (_items!.isEmpty) Text(l10n.notificationsEmpty)
        else
          for (final n in _items!)
            Card(
              child: ListTile(
                key: Key('notification-${n['id']}'),
                minVerticalPadding: 16,
                leading: Icon(n['read'] == true ? Icons.notifications_none : Icons.notifications_active, semanticLabel: ''),
                title: Text(label(l10n, 'n_${n['type']}'), style: TextStyle(fontWeight: n['read'] == true ? FontWeight.w400 : FontWeight.w700)),
                trailing: const Icon(Icons.chevron_right, semanticLabel: ''),
                onTap: () => _open(n),
              ),
            ),
      ],
    );
  }
}

/// Report (FR-60), reachable from every profile and chat. Optionally blocks at the same time.
Future<bool> showReportSheet(BuildContext context, {required String memberId, String? matchId}) async {
  final l10n = AppLocalizations.of(context);
  final sent = await showModalBottomSheet<bool>(
    context: context,
    isScrollControlled: true,
    builder: (_) => _ReportSheet(memberId: memberId, matchId: matchId),
  );
  if (sent == true && context.mounted) {
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(l10n.reportSent)));
  }
  return sent == true;
}

class _ReportSheet extends StatefulWidget {
  const _ReportSheet({required this.memberId, this.matchId});

  final String memberId;
  final String? matchId;

  @override
  State<_ReportSheet> createState() => _ReportSheetState();
}

class _ReportSheetState extends State<_ReportSheet> {
  final _note = TextEditingController();
  String _reason = 'other';
  bool _alsoBlock = true;

  @override
  void dispose() {
    _note.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Padding(
      padding: EdgeInsets.fromLTRB(24, 24, 24, 24 + MediaQuery.of(context).viewInsets.bottom),
      child: SingleChildScrollView(
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(l10n.reportTitle, style: Theme.of(context).textTheme.titleLarge),
          RadioGroup<String>(
            groupValue: _reason,
            onChanged: (v) => setState(() => _reason = v!),
            child: Column(children: [
              for (final r in ['fake_profile', 'scam_or_money', 'harassment', 'inappropriate_photos', 'married', 'underage', 'other'])
                RadioListTile<String>(key: Key('reason-$r'), title: Text(label(l10n, 'rr_$r')), value: r),
            ]),
          ),
          TextField(key: const Key('report-note'), controller: _note, maxLength: 1000, decoration: InputDecoration(labelText: l10n.reportNote)),
          CheckboxListTile(key: const Key('report-block'), value: _alsoBlock, title: Text(l10n.reportAlsoBlock), onChanged: (v) => setState(() => _alsoBlock = v!)),
          FilledButton(
            key: const Key('report-send'),
            onPressed: () async {
              final nav = Navigator.of(context);
              await AppScope.read(context).report(widget.memberId, _reason, _note.text, matchId: widget.matchId, alsoBlock: _alsoBlock);
              nav.pop(true);
            },
            child: Text(l10n.reportSend),
          ),
        ]),
      ),
    );
  }
}

/// The reporter sees what happened (FR-60: within 24 hours).
class MyReportsScreen extends StatefulWidget {
  const MyReportsScreen({super.key});

  @override
  State<MyReportsScreen> createState() => _MyReportsScreenState();
}

class _MyReportsScreenState extends State<MyReportsScreen> {
  List<Map<String, dynamic>>? _items;

  @override
  void initState() {
    super.initState();
    AppScope.read(context).myReports().then((v) {
      if (mounted) setState(() => _items = v);
    });
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return StepScaffold(
      title: l10n.myReportsTitle,
      onBack: () => Navigator.of(context).maybePop(),
      children: [
        if (_items == null) const Center(child: CircularProgressIndicator())
        else
          for (final r in _items!)
            Card(
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Text(label(l10n, 'rr_${r['reason']}'), style: Theme.of(context).textTheme.titleLarge),
                  Text(
                    r['outcome'] == null
                        ? l10n.reportOpen(DateTime.parse(r['dueAt'] as String).toLocal().toString().substring(0, 16))
                        : label(l10n, 'ro_${r['outcome']}'),
                    key: Key('report-outcome-${r['id']}'),
                  ),
                ]),
              ),
            ),
      ],
    );
  }
}

/// FR-90: help with a ticket number and a stated response time.
class SupportScreen extends StatefulWidget {
  const SupportScreen({super.key});

  @override
  State<SupportScreen> createState() => _SupportScreenState();
}

class _SupportScreenState extends State<SupportScreen> {
  final _message = TextEditingController();
  String _category = 'account';
  List<Map<String, dynamic>>? _tickets;
  String? _promise;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _message.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final t = await AppScope.read(context).tickets();
    if (mounted) setState(() => _tickets = t);
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.of(context);
    return StepScaffold(
      title: l10n.supportTitle,
      onBack: () => Navigator.of(context).maybePop(),
      children: [
        Text(l10n.supportNew, style: Theme.of(context).textTheme.titleLarge),
        DropdownButtonFormField<String>(
          key: const Key('ticket-topic'),
          isExpanded: true,
          initialValue: _category,
          decoration: InputDecoration(labelText: l10n.supportTopic),
          items: [for (final c in ['account', 'verification', 'matches', 'safety', 'payments', 'other']) DropdownMenuItem(value: c, child: Text(label(l10n, 'tc_$c')))],
          onChanged: (v) => setState(() => _category = v!),
        ),
        TextField(key: const Key('ticket-message'), controller: _message, maxLength: 2000, maxLines: 4, decoration: InputDecoration(labelText: l10n.supportMessage)),
        FilledButton(
          key: const Key('ticket-send'),
          onPressed: () async {
            final t = await state.openTicket(_category, _message.text);
            _message.clear();
            setState(() => _promise = l10n.supportPromise(t['number'] as String, t['responseHours'] as int));
            _load();
          },
          child: Text(l10n.supportSend),
        ),
        if (_promise != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text(_promise!, key: const Key('ticket-promise'), style: Theme.of(context).textTheme.titleLarge)),
        const Divider(height: 32),
        for (final t in _tickets ?? const <Map<String, dynamic>>[])
          Card(
            child: ListTile(
              key: Key('ticket-${t['id']}'),
              title: Text('${t['number']} · ${label(l10n, 'tc_${t['category']}')}'),
              subtitle: Text(label(l10n, 'st_${t['status']}')),
              onTap: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => TicketScreen(ticketId: t['id'] as String))),
            ),
          ),
      ],
    );
  }
}

class TicketScreen extends StatefulWidget {
  const TicketScreen({super.key, required this.ticketId});

  final String ticketId;

  @override
  State<TicketScreen> createState() => _TicketScreenState();
}

class _TicketScreenState extends State<TicketScreen> {
  final _reply = TextEditingController();
  Map<String, dynamic>? _t;

  @override
  void initState() {
    super.initState();
    AppScope.read(context).ticket(widget.ticketId).then((t) {
      if (mounted) setState(() => _t = t);
    });
  }

  @override
  void dispose() {
    _reply.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final t = _t;
    return StepScaffold(
      title: t == null ? l10n.supportTitle : t['number'] as String,
      body: t == null ? null : label(l10n, 'st_${t['status']}'),
      onBack: () => Navigator.of(context).maybePop(),
      children: [
        if (t == null) const Center(child: CircularProgressIndicator())
        else ...[
          for (final m in (t['messages'] as List<dynamic>).cast<Map<String, dynamic>>())
            Card(
              child: Padding(
                padding: const EdgeInsets.all(12),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(m['fromStaff'] == true ? l10n.supportUs : l10n.supportYou, style: const TextStyle(fontWeight: FontWeight.w700)),
                  Text(m['body'] as String),
                ]),
              ),
            ),
          TextField(key: const Key('ticket-reply'), controller: _reply, maxLines: 3, maxLength: 2000),
          FilledButton(
            key: const Key('ticket-reply-send'),
            onPressed: () async {
              final updated = await AppScope.read(context).replyTicket(widget.ticketId, _reply.text);
              _reply.clear();
              if (mounted) setState(() => _t = updated);
            },
            child: Text(l10n.supportSend),
          ),
        ],
      ],
    );
  }
}
