import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';

// Slice J (docs/ui/screens/J-support-safety.md), J6. FR-60: report from every profile and chat, optionally blocking at
// the same time; the reporter is told where the outcome will appear.

const reportReasons = ['fake_profile', 'scam_or_money', 'harassment', 'inappropriate_photos', 'married', 'underage', 'other'];

/// Returns true once a report was sent, however the sheet is closed afterwards.
Future<bool> showReportSheet(BuildContext context, {required String memberId, String? matchId}) async {
  var sent = false;
  await showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    sheetAnimationStyle: AnimationStyle(duration: AppMotion.of(context), reverseDuration: AppMotion.of(context)),
    builder: (_) => ReportSheet(memberId: memberId, matchId: matchId, onSent: () => sent = true),
  );
  return sent;
}

class ReportSheet extends StatefulWidget {
  const ReportSheet({super.key, required this.memberId, this.matchId, required this.onSent});

  final String memberId;
  final String? matchId;
  final VoidCallback onSent;

  @override
  State<ReportSheet> createState() => _ReportSheetState();
}

class _ReportSheetState extends State<ReportSheet> {
  final _note = TextEditingController();
  String? _reason;
  bool _alsoBlock = true;
  bool _tried = false;
  bool _busy = false;
  bool _sent = false;
  Object? _error;

  @override
  void dispose() {
    _note.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    setState(() {
      _tried = true;
      _error = null;
    });
    final reason = _reason;
    if (reason == null) return;
    setState(() => _busy = true);
    try {
      await AppScope.read(context).report(widget.memberId, reason, _note.text.trim(), matchId: widget.matchId, alsoBlock: _alsoBlock);
      widget.onSent();
      if (mounted) setState(() => _sent = true);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e); // the choice and the note stay
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final keyboard = MediaQuery.viewInsetsOf(context).bottom;
    if (_sent) {
      return AppBottomSheet(
        key: const Key('report-sent'),
        icon: Icons.check_circle_outline,
        title: l10n.reportSentTitle,
        body: l10n.reportSentBody,
        actions: [PrimaryButton(key: const Key('report-done'), label: l10n.doneButton, onPressed: () => Navigator.of(context).pop())],
      );
    }
    final e = _error;
    return Padding(
      padding: EdgeInsets.only(bottom: keyboard),
      child: AppBottomSheet(
        title: l10n.reportTitle,
        actions: [PrimaryButton(key: const Key('report-send'), label: l10n.reportSend, busy: _busy, onPressed: _send)],
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (e != null) ...[
              AppBanner(kind: BannerKind.error, message: errorMessage(l10n, e)),
              const SizedBox(height: AppSpace.m),
            ],
            OptionList(
              keyPrefix: 'reason-',
              options: [for (final r in reportReasons) (r, label(l10n, 'rr_$r'))],
              selected: {?_reason},
              onChanged: (v) => setState(() => _reason = v),
            ),
            if (_tried && _reason == null) FieldError(l10n.reportNeedReason, key: const Key('report-reason-error')),
            const SizedBox(height: AppSpace.l),
            InputField(
              fieldKey: const Key('report-note'),
              label: l10n.reportNote,
              controller: _note,
              maxLines: 3,
              maxLength: 1000,
              textCapitalization: TextCapitalization.sentences,
            ),
            SwitchRow(key: const Key('report-block'), title: l10n.reportAlsoBlock, value: _alsoBlock, onChanged: (v) => setState(() => _alsoBlock = v)),
          ],
        ),
      ),
    );
  }
}
