import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/dialer.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../shared/when.dart';

// Slice J (docs/ui/screens/J-support-safety.md). FR-90: help with a ticket number and a stated response time;
// FR-60: the reporter sees what happened within 24 hours.

const ticketTopics = ['account', 'verification', 'matches', 'safety', 'payments', 'other'];

/// J1: your requests for help, newest first, with Ask for help pinned.
class SupportScreen extends StatefulWidget {
  const SupportScreen({super.key});

  @override
  State<SupportScreen> createState() => _SupportScreenState();
}

class _SupportScreenState extends State<SupportScreen> {
  List<Map<String, dynamic>>? _tickets;
  Object? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final t = await AppScope.read(context).tickets();
      t.sort((a, b) => (b['createdAt'] as String).compareTo(a['createdAt'] as String));
      if (mounted) setState(() => _tickets = t);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  Future<void> _push(Widget screen) async {
    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => screen));
    if (mounted) _load(); // a new request or a reply changes the list
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final tickets = _tickets;
    final e = _error;
    return StepPage(
      title: l10n.supportTitle,
      body: l10n.supportBody,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('ticket-new'), label: l10n.supportNew, icon: Icons.edit_outlined, onPressed: () => _push(const NewTicketScreen())),
      children: [
        SectionHeading(title: l10n.supportYourRequests),
        if (tickets == null && e != null)
          ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)
        else if (tickets == null)
          const LoadingSkeleton(rows: 2)
        else if (tickets.isEmpty)
          Padding(
            padding: const EdgeInsets.only(bottom: AppSpace.m),
            child: Text(l10n.supportEmpty, key: const Key('tickets-empty'), style: Theme.of(context).textTheme.bodyLarge),
          )
        else
          for (final t in tickets)
            CaseCard(
              key: Key('ticket-${t['id']}'),
              title: label(l10n, 'tc_${t['category']}'),
              subtitle: l10n.ticketNumber(t['number'] as String),
              status: CaseStatus.fromTicket(t['status'] as String?),
              statusKey: Key('ticket-status-${t['id']}'),
              lines: ticketLines(context, l10n, t),
              onTap: () => _push(TicketScreen(ticketId: t['id'] as String)),
            ),
        SectionHeading(title: l10n.meSectionSafety),
        SectionRow(key: const Key('open-safety-tips'), icon: Icons.health_and_safety_outlined, title: l10n.safetyTipsTitle, onTap: () => _push(const SafetyTipsScreen())),
        SectionRow(key: const Key('open-my-reports-from-support'), icon: Icons.flag_outlined, title: l10n.myReportsTitle, onTap: () => _push(const MyReportsScreen())),
      ],
    );
  }
}

/// "Asked on …", then while it waits "We reply by …" (or that it is late and was passed on).
List<String> ticketLines(BuildContext context, AppLocalizations l10n, Map<String, dynamic> t) => [
      l10n.ticketAsked(dayAndTime(context, t['createdAt'] as String?)),
      if (CaseStatus.fromTicket(t['status'] as String?) == CaseStatus.waiting)
        t['escalated'] == true ? l10n.ticketLate : l10n.ticketDue(dayAndTime(context, t['responseDueAt'] as String?)),
    ];

/// J2: one topic, a few words, Send. Then J3.
class NewTicketScreen extends StatefulWidget {
  const NewTicketScreen({super.key, this.topic});

  /// Chosen in advance, e.g. Safety from My reports.
  final String? topic;

  @override
  State<NewTicketScreen> createState() => _NewTicketScreenState();
}

class _NewTicketScreenState extends State<NewTicketScreen> {
  final _message = TextEditingController();
  late String? _topic = widget.topic;
  bool _tried = false;
  bool _busy = false;
  Object? _error;

  @override
  void dispose() {
    _message.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    setState(() {
      _tried = true;
      _error = null;
    });
    final topic = _topic;
    if (topic == null || _message.text.trim().isEmpty) return;
    setState(() => _busy = true);
    final nav = Navigator.of(context);
    try {
      final t = await AppScope.read(context).openTicket(topic, _message.text.trim());
      nav.pushReplacement(MaterialPageRoute<void>(builder: (_) => TicketSentScreen(ticket: t)));
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e); // what was written stays
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final e = _error;
    return StepPage(
      title: l10n.supportNew,
      body: l10n.supportAskBody,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('ticket-send'), label: l10n.supportSend, icon: Icons.send_outlined, busy: _busy, onPressed: _send),
      children: [
        if (e != null) ...[
          AppBanner(kind: BannerKind.error, message: errorMessage(l10n, e)),
          const SizedBox(height: AppSpace.m),
        ],
        SectionHeading(title: l10n.supportTopic),
        OptionList(
          keyPrefix: 'topic-',
          options: [for (final c in ticketTopics) (c, label(l10n, 'tc_$c'))],
          selected: {?_topic},
          onChanged: (v) => setState(() => _topic = v),
        ),
        if (_tried && _topic == null) FieldError(l10n.ticketNeedTopic, key: const Key('ticket-topic-error')),
        const SizedBox(height: AppSpace.l),
        InputField(
          fieldKey: const Key('ticket-message'),
          label: l10n.supportMessage,
          controller: _message,
          maxLines: 5,
          maxLength: 2000,
          textCapitalization: TextCapitalization.sentences,
          error: _tried && _message.text.trim().isEmpty ? l10n.ticketNeedMessage : null,
          onChanged: (_) => setState(() {}),
        ),
      ],
    );
  }
}

/// J3: the ticket number and when we reply.
class TicketSentScreen extends StatelessWidget {
  const TicketSentScreen({super.key, required this.ticket});

  final Map<String, dynamic> ticket;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    return StepPage(
      title: l10n.ticketSentTitle,
      onBack: () => Navigator.of(context).maybePop(),
      primary: PrimaryButton(key: const Key('ticket-done'), label: l10n.doneButton, onPressed: () => Navigator.of(context).maybePop()),
      children: [
        Text(ticket['number'] as String, style: text.headlineMedium),
        const SizedBox(height: AppSpace.m),
        Text(l10n.supportPromise(ticket['number'] as String, ticket['responseHours'] as int), key: const Key('ticket-promise'), style: text.bodyLarge),
        const SizedBox(height: AppSpace.xs),
        Text(l10n.ticketBy(dayAndTime(context, ticket['responseDueAt'] as String?)), style: text.bodyLarge),
      ],
    );
  }
}

/// J4: a request for help as a conversation; reply while it is open.
class TicketScreen extends StatefulWidget {
  const TicketScreen({super.key, required this.ticketId});

  final String ticketId;

  @override
  State<TicketScreen> createState() => _TicketScreenState();
}

class _TicketScreenState extends State<TicketScreen> {
  final _reply = TextEditingController();
  Map<String, dynamic>? _t;
  Object? _error;
  Object? _sendError;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _reply.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final t = await AppScope.read(context).ticket(widget.ticketId);
      if (mounted) setState(() => _t = t);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  Future<void> _send() async {
    final body = _reply.text.trim();
    if (body.isEmpty) return;
    setState(() {
      _busy = true;
      _sendError = null;
    });
    try {
      final updated = await AppScope.read(context).replyTicket(widget.ticketId, body);
      _reply.clear();
      if (mounted) setState(() => _t = updated);
    } on ApiException catch (e) {
      if (mounted) setState(() => _sendError = e); // the text stays in the box
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final t = _t;
    final e = _error;
    final se = _sendError;
    final status = CaseStatus.fromTicket(t?['status'] as String?);
    final nav = Navigator.of(context);
    return StepPage(
      title: t == null ? l10n.supportTitle : l10n.ticketNumber(t['number'] as String),
      onBack: () => nav.maybePop(),
      topActions: const [LanguageButton()],
      primary: t == null || status == CaseStatus.closed
          ? null
          : ChatComposer(
              controller: _reply,
              hint: l10n.supportMessage,
              sendLabel: l10n.supportSend,
              onSend: _send,
              busy: _busy,
              fieldKey: const Key('ticket-reply'),
              sendKey: const Key('ticket-reply-send'),
            ),
      children: [
        if (t == null && e != null)
          ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)
        else if (t == null)
          const LoadingSkeleton(rows: 3)
        else ...[
          Text(label(l10n, 'tc_${t['category']}'), style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: AppSpace.s),
          Align(alignment: AlignmentDirectional.centerStart, child: CaseStatusPill(key: const Key('ticket-status'), status: status)),
          for (final line in ticketLines(context, l10n, t).skip(1)) ...[
            const SizedBox(height: AppSpace.s),
            Text(line, style: Theme.of(context).textTheme.bodyLarge),
          ],
          const SizedBox(height: AppSpace.l),
          for (final m in (t['messages'] as List<dynamic>).cast<Map<String, dynamic>>())
            Padding(
              padding: const EdgeInsets.only(bottom: AppSpace.s),
              child: Column(
                crossAxisAlignment: m['fromStaff'] == true ? CrossAxisAlignment.start : CrossAxisAlignment.end,
                children: [
                  Text(m['fromStaff'] == true ? l10n.supportUs : l10n.supportYou, style: Theme.of(context).textTheme.labelLarge),
                  const SizedBox(height: AppSpace.xs),
                  ChatBubble(text: m['body'] as String, mine: m['fromStaff'] != true, time: chatTime(context, m['at'] as String?)),
                ],
              ),
            ),
          if (se != null) AppBanner(kind: BannerKind.error, message: errorMessage(l10n, se)),
          if (status == CaseStatus.closed) ...[
            AppBanner(key: const Key('ticket-closed'), kind: BannerKind.info, message: l10n.ticketClosed),
            const SizedBox(height: AppSpace.m),
            SecondaryButton(
              key: const Key('ticket-ask-again'),
              label: l10n.supportNew,
              onPressed: () => nav.pushReplacement(MaterialPageRoute<void>(builder: (_) => NewTicketScreen(topic: t['category'] as String?))),
            ),
          ],
        ],
      ],
    );
  }
}

/// J5: plain tips and the official helplines (112: ERSS; 1930: National Cyber Crime Helpline). Each number is shown
/// with its purpose, and its button opens the dialler with the number filled in; it never calls by itself (owner
/// decision J-Q2). With no phone app, the number is copied instead.
class SafetyTipsScreen extends StatefulWidget {
  const SafetyTipsScreen({super.key});

  @override
  State<SafetyTipsScreen> createState() => _SafetyTipsScreenState();
}

class _SafetyTipsScreenState extends State<SafetyTipsScreen> {
  String? _copied;

  Future<void> _dial(String number) async {
    setState(() => _copied = null);
    if (await PhoneDialer.open(number)) return;
    try {
      await Clipboard.setData(ClipboardData(text: number));
      if (mounted) setState(() => _copied = number); // said only once it really is copied
    } on PlatformException {
      // Nothing more to do: the number stays visible on screen with its purpose.
    }
  }

  Widget _helpline(AppLocalizations l10n, String number, String purpose) => Padding(
        padding: const EdgeInsets.only(bottom: AppSpace.m),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          IconLine(key: Key('helpline-$number'), icon: Icons.local_phone_outlined, text: purpose),
          SecondaryButton(key: Key('call-$number'), label: l10n.safetyCallButton(number), icon: Icons.dialpad, onPressed: () => _dial(number)),
        ]),
      );

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final copied = _copied;
    return StepPage(
      title: l10n.safetyTipsTitle,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      children: [
        IconLine(icon: Icons.groups_outlined, text: l10n.safetyTip1),
        IconLine(icon: Icons.money_off, text: l10n.safetyTip2),
        IconLine(icon: Icons.chat_outlined, text: l10n.safetyTip3),
        IconLine(icon: Icons.trending_up, text: l10n.safetyTip4),
        IconLine(icon: Icons.flag_outlined, text: l10n.safetyTip5),
        SectionHeading(title: l10n.safetyDangerTitle),
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpace.m),
          child: Text(l10n.safetyDialHint, style: Theme.of(context).textTheme.bodyMedium!.copyWith(color: AppColors.inkMuted)),
        ),
        if (copied != null) ...[
          Semantics(liveRegion: true, child: AppBanner(key: const Key('dialer-fallback'), kind: BannerKind.info, message: l10n.safetyNoDialer(copied))),
          const SizedBox(height: AppSpace.m),
        ],
        _helpline(l10n, '112', l10n.safety112),
        _helpline(l10n, '1930', l10n.safety1930),
      ],
    );
  }
}

/// J7: each report's status, its outcome in words, and a way to ask support about it.
class MyReportsScreen extends StatefulWidget {
  const MyReportsScreen({super.key});

  @override
  State<MyReportsScreen> createState() => _MyReportsScreenState();
}

class _MyReportsScreenState extends State<MyReportsScreen> {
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
      final v = await AppScope.read(context).myReports();
      v.sort((a, b) => (b['createdAt'] as String).compareTo(a['createdAt'] as String));
      if (mounted) setState(() => _items = v);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final items = _items;
    final e = _error;
    final nav = Navigator.of(context);
    return StepPage(
      title: l10n.myReportsTitle,
      body: l10n.myReportsBody,
      onBack: () => nav.maybePop(),
      topActions: const [LanguageButton()],
      children: [
        if (items == null && e != null)
          ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)
        else if (items == null)
          const LoadingSkeleton(rows: 2)
        else if (items.isEmpty)
          EmptyState(key: const Key('reports-empty'), icon: Icons.flag_outlined, title: l10n.myReportsEmpty)
        else
          for (final r in items)
            CaseCard(
              key: Key('report-${r['id']}'),
              // Who was reported (owner decision J-Q1); null once they asked to delete their account. An older server
              // without the field shows the reason as the title, as before.
              title: r.containsKey('reportedFirstName') ? (r['reportedFirstName'] as String? ?? l10n.reportLeftMember) : label(l10n, 'rr_${r['reason']}'),
              subtitle: r.containsKey('reportedFirstName')
                  ? '${label(l10n, 'rr_${r['reason']}')} · ${l10n.reportedOn(dayAndTime(context, r['createdAt'] as String?))}'
                  : l10n.reportedOn(dayAndTime(context, r['createdAt'] as String?)),
              status: CaseStatus.fromReport(r['outcome']),
              lines: [
                if (r['outcome'] == null)
                  l10n.reportDue(dayAndTime(context, r['dueAt'] as String?))
                else ...[
                  label(l10n, 'ro_${r['outcome']}'),
                  l10n.reportDecided(dayAndTime(context, r['resolvedAt'] as String?)),
                ],
              ],
              statusKey: Key('report-outcome-${r['id']}'),
              actions: [
                if (r['outcome'] != null)
                  TextAction(
                    key: Key('report-ask-${r['id']}'),
                    label: l10n.reportAskSupport,
                    onPressed: () => nav.push(MaterialPageRoute<void>(builder: (_) => const NewTicketScreen(topic: 'safety'))),
                  ),
              ],
            ),
      ],
    );
  }
}
