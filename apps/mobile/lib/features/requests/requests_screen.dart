import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../home/updates_button.dart';
import '../matches/match_screens.dart';
import '../shared/when.dart';

// Slice F (docs/ui/screens/F-requests.md). FR-51: every like and number request with its status and history.

/// F1: received and sent requests, each with a status pill and a dated history; received open ones can be answered.
class RequestsScreen extends StatefulWidget {
  const RequestsScreen({super.key, this.onBack, this.onOpenSuggestions});

  /// Set when the screen is pushed (from a notification): shows Back instead of the tab's top bar.
  final VoidCallback? onBack;

  /// Switches the bottom bar to Suggestions, from the empty states.
  final VoidCallback? onOpenSuggestions;

  @override
  State<RequestsScreen> createState() => _RequestsScreenState();
}

class _RequestsScreenState extends State<RequestsScreen> {
  String _direction = 'received';
  final List<Map<String, dynamic>> _items = [];
  int _page = 0;
  int _total = 0;
  bool _loading = true;
  bool _loadingMore = false;
  Object? _error;
  String? _busyId;

  /// The line after an answer, and the match it can open.
  String? _notice;
  bool _noticeIsWarning = false;
  String? _noticeMatchId;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load({bool more = false}) async {
    final direction = _direction;
    setState(() {
      _error = null;
      if (more) {
        _loadingMore = true;
      } else {
        _loading = true;
      }
    });
    try {
      final page = await AppScope.read(context).requestsPage(direction, more ? _page + 1 : 1);
      if (!mounted || direction != _direction) return;
      setState(() {
        if (!more) _items.clear();
        _items.addAll((page['items'] as List<dynamic>).cast<Map<String, dynamic>>());
        _page = page['page'] as int? ?? 1;
        _total = page['total'] as int? ?? _items.length;
      });
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) {
        setState(() {
          _loading = false;
          _loadingMore = false;
        });
      }
    }
  }

  void _switch(String direction) {
    setState(() {
      _direction = direction;
      _notice = null;
      _items.clear();
    });
    _load();
  }

  Future<void> _answer(Map<String, dynamic> r, bool accept) async {
    final l10n = AppLocalizations.of(context);
    final name = _name(r);
    final number = r['kind'] == 'number_request';
    if (!accept) {
      final ok = await showConfirmDialog(
        context,
        title: l10n.declineTitle(name),
        consequences: [number ? l10n.declineNumberBody(name) : l10n.declineLikeBody(name)],
        confirmLabel: l10n.declineConfirm,
        cancelLabel: l10n.cancelButton,
        destructive: true,
      );
      if (!ok || !mounted) return;
    }
    setState(() => _busyId = r['id'] as String);
    try {
      await AppScope.read(context).answerRequest(r['id'] as String, accept);
      if (!mounted) return;
      setState(() {
        _noticeIsWarning = false;
        _noticeMatchId = accept ? r['matchId'] as String? : null;
        _notice = !accept
            ? l10n.declinedNotice(name)
            : number
                ? l10n.acceptedNumberNotice
                : l10n.acceptedLikeNotice(name);
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _noticeIsWarning = true;
        _noticeMatchId = null;
        _notice = e.code == 'invalid_state' ? l10n.requestAlreadyAnswered : errorMessage(l10n, e);
      });
    } finally {
      if (mounted) setState(() => _busyId = null);
    }
    await _load();
  }

  Future<void> _openMatch(String matchId) async {
    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => MatchScreen(matchId: matchId)));
    if (mounted) _load();
  }

  static String _name(Map<String, dynamic> r) => (r['other'] as Map<String, dynamic>?)?['firstName'] as String? ?? '';

  Widget _card(BuildContext context, Map<String, dynamic> r) {
    final l10n = AppLocalizations.of(context);
    final id = r['id'] as String;
    final received = r['direction'] == 'received';
    final number = r['kind'] == 'number_request';
    final status = r['status'] as String? ?? 'sent';
    final open = status == 'sent' || status == 'seen';
    final matchId = r['matchId'] as String?;
    final what = number
        ? (received ? l10n.requestNumberReceived : l10n.requestNumberSent)
        : (received ? l10n.requestLikeReceived : l10n.requestLikeSent);
    return RequestCard(
      key: Key('request-$id'),
      name: _name(r),
      what: what,
      status: RequestStatus.fromApi(status),
      statusKey: Key('status-$id'),
      history: [
        l10n.historySent(dayAndTime(context, r['sentAt'] as String?)),
        if (r['seenAt'] != null) l10n.historySeen(dayAndTime(context, r['seenAt'] as String?)),
        if (r['respondedAt'] != null && (status == 'accepted' || status == 'declined')) l10n.historyAnswered(dayAndTime(context, r['respondedAt'] as String?)),
        if (open && r['expiresAt'] != null) l10n.historyOpenUntil(shortDate(context, r['expiresAt'] as String?)),
      ],
      actions: [
        if (received && open) ...[
          SecondaryButton(
            key: Key('accept-$id'),
            label: number ? l10n.acceptNumberButton : l10n.acceptLikeButton,
            busy: _busyId == id,
            onPressed: _busyId == null ? () => _answer(r, true) : null,
          ),
          TextAction(
            key: Key('decline-$id'),
            label: l10n.declineRequestButton,
            onPressed: _busyId == null ? () => _answer(r, false) : null,
          ),
        ],
        if (status == 'accepted' && matchId != null)
          TextAction(
            key: Key('open-match-$id'),
            icon: Icons.chat_bubble_outline,
            label: l10n.openChatButton,
            onPressed: () => _openMatch(matchId),
          ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final e = _error;
    final sent = _direction == 'sent';
    final List<Widget> content;
    if (e != null && _items.isEmpty) {
      content = [ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)];
    } else if (_loading && _items.isEmpty) {
      content = const [LoadingSkeleton(rows: 3)];
    } else if (_items.isEmpty) {
      content = [
        EmptyState(
          key: const Key('requests-empty'),
          icon: sent ? Icons.send_outlined : Icons.inbox_outlined,
          title: sent ? l10n.sentEmptyTitle : l10n.requestsEmptyTitle,
          body: sent ? l10n.sentEmptyBody : l10n.requestsEmptyBody,
          actionLabel: widget.onOpenSuggestions == null ? null : l10n.seeSuggestionsButton,
          onAction: widget.onOpenSuggestions,
        ),
      ];
    } else {
      content = [
        for (final r in _items) _card(context, r),
        if (_items.length < _total)
          SecondaryButton(
            key: const Key('requests-more'),
            label: l10n.showMoreButton,
            busy: _loadingMore,
            onPressed: _loadingMore ? null : () => _load(more: true),
          ),
      ];
    }
    final notice = _notice;
    return StepPage(
      title: l10n.requestsTitle,
      body: l10n.requestsBody,
      onBack: widget.onBack,
      topActions: widget.onBack == null ? const [UpdatesButton(), LanguageButton()] : const [LanguageButton()],
      wrapActions: widget.onBack == null,
      children: [
        SegmentTabs<String>(
          segments: [
            ('received', l10n.receivedTab, const Key('tab-received')),
            ('sent', l10n.sentTab, const Key('tab-sent')),
          ],
          selected: _direction,
          onChanged: _switch,
        ),
        const SizedBox(height: AppSpace.l),
        if (notice != null) ...[
          AppBanner(
            key: const Key('requests-notice'),
            kind: _noticeIsWarning ? BannerKind.warning : BannerKind.success,
            message: notice,
            actionLabel: _noticeMatchId == null ? null : l10n.openChatButton,
            onAction: _noticeMatchId == null ? null : () => _openMatch(_noticeMatchId!),
          ),
          const SizedBox(height: AppSpace.l),
        ],
        ...content,
      ],
    );
  }
}
