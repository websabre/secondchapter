import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'badges.dart';

/// Where a request for help or a report stands (slice J). Each has its own icon and words, never colour alone.
enum CaseStatus {
  waiting,
  answered,
  closed,
  checking,
  decided;

  /// A ticket's API status; unknown codes show as waiting rather than crash.
  static CaseStatus fromTicket(String? code) => switch (code) {
        'answered' => CaseStatus.answered,
        'closed' => CaseStatus.closed,
        _ => CaseStatus.waiting,
      };

  /// A report is decided once it has an outcome.
  static CaseStatus fromReport(Object? outcome) => outcome == null ? CaseStatus.checking : CaseStatus.decided;
}

class CaseStatusPill extends StatelessWidget {
  const CaseStatusPill({super.key, required this.status});

  final CaseStatus status;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final (icon, label, bg, fg) = switch (status) {
      CaseStatus.waiting => (Icons.schedule, l10n.st_open, AppColors.primaryContainer, AppColors.onPrimaryContainer),
      CaseStatus.answered => (Icons.mark_chat_read_outlined, l10n.st_answered, AppColors.successContainer, AppColors.onSuccessContainer),
      CaseStatus.closed => (Icons.check, l10n.st_closed, AppColors.muted, AppColors.inkMuted),
      CaseStatus.checking => (Icons.manage_search, l10n.caseChecking, AppColors.primaryContainer, AppColors.onPrimaryContainer),
      CaseStatus.decided => (Icons.gavel_outlined, l10n.caseDecided, AppColors.successContainer, AppColors.onSuccessContainer),
    };
    return Pill(icon: icon, label: label, background: bg, foreground: fg);
  }
}

/// One request for help or one report: a title and subtitle, its status, dated history lines, and an action slot.
/// Everything but the actions reads as one item; with [onTap] the item is a button that opens it.
class CaseCard extends StatelessWidget {
  const CaseCard({
    super.key,
    required this.title,
    this.subtitle,
    required this.status,
    this.lines = const [],
    this.statusKey,
    this.onTap,
    this.actions = const [],
  });

  final String title;
  final String? subtitle;
  final CaseStatus status;
  final List<String> lines;
  final Key? statusKey;
  final VoidCallback? onTap;
  final List<Widget> actions;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final summary = MergeSemantics(
      child: Semantics(
        button: onTap != null,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(title, style: text.titleMedium),
                      if (subtitle != null) ...[
                        const SizedBox(height: AppSpace.xs),
                        Text(subtitle!, style: text.bodyMedium!.copyWith(color: AppColors.inkMuted)),
                      ],
                    ],
                  ),
                ),
                if (onTap != null) const ExcludeSemantics(child: Icon(Icons.chevron_right, color: AppColors.inkMuted)),
              ],
            ),
            const SizedBox(height: AppSpace.m),
            Align(alignment: AlignmentDirectional.centerStart, child: KeyedSubtree(key: statusKey, child: CaseStatusPill(status: status))),
            for (final line in lines) ...[
              const SizedBox(height: AppSpace.s),
              Text(line, style: text.bodyLarge),
            ],
          ],
        ),
      ),
    );
    // The tap target and the summary are one node: "Payments, Ticket SC-001041, Waiting for us, …, button".
    final top = MergeSemantics(
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: EdgeInsets.fromLTRB(AppSpace.l, AppSpace.l, AppSpace.l, actions.isEmpty ? AppSpace.l : AppSpace.s),
          child: summary,
        ),
      ),
    );
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpace.m),
      child: Material(
        color: AppColors.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(AppRadius.card),
          side: const BorderSide(color: AppColors.divider),
        ),
        clipBehavior: Clip.antiAlias,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            top,
            if (actions.isNotEmpty)
              Padding(
                padding: const EdgeInsets.fromLTRB(AppSpace.s, 0, AppSpace.l, AppSpace.s),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [for (final a in actions) Align(alignment: AlignmentDirectional.centerStart, child: a)],
                ),
              ),
          ],
        ),
      ),
    );
  }
}
