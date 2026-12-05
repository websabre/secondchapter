import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'scaled_icon.dart';
import 'sheets.dart';

/// A small rounded label: icon plus words, never colour alone. Not tappable on its own.
class Pill extends StatelessWidget {
  const Pill({super.key, required this.icon, required this.label, required this.background, required this.foreground});

  final IconData icon;
  final String label;
  final Color background;
  final Color foreground;

  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: AppSpace.m, vertical: AppSpace.xs),
        decoration: BoxDecoration(color: background, borderRadius: BorderRadius.circular(AppRadius.chip)),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            ExcludeSemantics(child: ScaledIcon(icon, size: AppSize.icon * 0.75, color: foreground)),
            const SizedBox(width: AppSpace.xs + 2),
            Flexible(
              child: Text(label, style: Theme.of(context).textTheme.labelMedium!.copyWith(color: foreground)),
            ),
          ],
        ),
      );
}

/// "Marital status verified" in marigold. Tapping it explains what was checked (checkpoint 1 decision 7).
class VerifiedBadge extends StatelessWidget {
  const VerifiedBadge({super.key, this.onTap});

  /// Defaults to a bottom sheet with the explanation.
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Semantics(
      button: true,
      label: l10n.badgeMaritalVerified,
      excludeSemantics: true,
      child: InkWell(
        key: const Key('verified-badge'),
        borderRadius: BorderRadius.circular(AppRadius.chip),
        onTap: onTap ?? () => showVerifiedBadgeDetail(context),
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: AppSize.tapTarget),
          child: Align(
            alignment: AlignmentDirectional.centerStart,
            widthFactor: 1,
            child: Pill(
              icon: Icons.verified_outlined,
              label: l10n.badgeMaritalVerified,
              background: AppColors.accentContainer,
              foreground: AppColors.onAccentContainer,
            ),
          ),
        ),
      ),
    );
  }
}

Future<void> showVerifiedBadgeDetail(BuildContext context) {
  final l10n = AppLocalizations.of(context);
  return showAppBottomSheet<void>(
    context,
    title: l10n.badgeMaritalVerified,
    icon: Icons.verified_outlined,
    body: l10n.badgeMaritalVerifiedDetail,
    actions: [_CloseButton(label: l10n.closeButton)],
  );
}

class _CloseButton extends StatelessWidget {
  const _CloseButton({required this.label});

  final String label;

  @override
  Widget build(BuildContext context) => SizedBox(
        width: double.infinity,
        child: OutlinedButton(onPressed: () => Navigator.of(context).pop(), child: Text(label)),
      );
}

/// When the person was last active. Profiles inactive for more than 14 days are never shown, so this is
/// always recent.
class ActiveBadge extends StatelessWidget {
  const ActiveBadge({super.key, required this.daysAgo});

  final int daysAgo;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final today = daysAgo <= 0;
    return Pill(
      icon: today ? Icons.circle : Icons.schedule,
      label: today ? l10n.activeToday : l10n.activeDaysAgo(daysAgo),
      background: today ? AppColors.successContainer : AppColors.muted,
      foreground: today ? AppColors.onSuccessContainer : AppColors.inkMuted,
    );
  }
}

/// How often the person replies. Null means too new to say ("New member").
class ReplyRateChip extends StatelessWidget {
  const ReplyRateChip({super.key, required this.percent});

  final int? percent;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Pill(
      icon: percent == null ? Icons.waving_hand_outlined : Icons.chat_bubble_outline,
      label: percent == null ? l10n.replyRateNew : l10n.replyRate(percent!),
      background: AppColors.muted,
      foreground: AppColors.ink,
    );
  }
}

/// Every like, message and number request has a visible status (CLAUDE.md product rules).
enum RequestStatus {
  sent,
  seen,
  accepted,
  declined,
  expired,
  withdrawn;

  /// The API's status code; unknown codes show as sent rather than crash.
  static RequestStatus fromApi(String code) =>
      RequestStatus.values.firstWhere((s) => s.name == code, orElse: () => RequestStatus.sent);
}

class StatusPill extends StatelessWidget {
  const StatusPill({super.key, required this.status});

  final RequestStatus status;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final (icon, label, bg, fg) = switch (status) {
      RequestStatus.sent => (Icons.send_outlined, l10n.rstatus_sent, AppColors.muted, AppColors.ink),
      RequestStatus.seen => (Icons.visibility_outlined, l10n.rstatus_seen, AppColors.primaryContainer, AppColors.onPrimaryContainer),
      RequestStatus.accepted => (Icons.check_circle_outline, l10n.rstatus_accepted, AppColors.successContainer, AppColors.onSuccessContainer),
      RequestStatus.declined => (Icons.do_not_disturb_on_outlined, l10n.rstatus_declined, AppColors.muted, AppColors.inkMuted),
      RequestStatus.expired => (Icons.hourglass_bottom, l10n.rstatus_expired, AppColors.warningContainer, AppColors.onWarningContainer),
      RequestStatus.withdrawn => (Icons.undo, l10n.rstatus_withdrawn, AppColors.muted, AppColors.inkMuted),
    };
    return Pill(key: Key('status-${status.name}'), icon: icon, label: label, background: bg, foreground: fg);
  }
}
