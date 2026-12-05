import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'scaled_icon.dart';

enum Delivery { sending, sent, seen, failed }

/// One chat message. Mine sit on the right in light teal, theirs on the left in white. Under my messages:
/// the time and Sent or Seen. A failed message says "Not sent. Tap to try again" and the whole line is the
/// retry button (checkpoint 1 decision 4); the screen keeps the typed text.
class ChatBubble extends StatelessWidget {
  const ChatBubble({super.key, required this.text, required this.mine, required this.time, this.delivery = Delivery.sent, this.onRetry});

  final String text;
  final bool mine;

  /// Already formatted for the member's language, e.g. "10:42 am".
  final String time;
  final Delivery delivery;
  final VoidCallback? onRetry;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context).textTheme;
    final failed = mine && delivery == Delivery.failed;
    final radius = Radius.circular(AppRadius.bubble);
    const corner = Radius.circular(AppSpace.xs);
    final bubble = Container(
      padding: const EdgeInsets.symmetric(horizontal: AppSpace.l, vertical: AppSpace.m),
      decoration: BoxDecoration(
        color: mine ? AppColors.primaryContainer : AppColors.surface,
        border: mine ? (failed ? Border.all(color: AppColors.error, width: AppSize.outlineWidth) : null) : Border.all(color: AppColors.divider),
        borderRadius: BorderRadius.only(
          topLeft: radius,
          topRight: radius,
          bottomLeft: mine ? radius : corner,
          bottomRight: mine ? corner : radius,
        ),
      ),
      child: Text(text, style: theme.bodyLarge!.copyWith(color: mine ? AppColors.onPrimaryContainer : AppColors.ink)),
    );

    final (IconData? icon, String? status) = !mine
        ? (null, null)
        : switch (delivery) {
            Delivery.sending => (Icons.schedule, l10n.msgSending),
            Delivery.sent => (Icons.done, l10n.msgSent),
            Delivery.seen => (Icons.done_all, l10n.msgSeen),
            Delivery.failed => (Icons.error_outline, l10n.msgNotSent),
          };
    final meta = failed
        ? Semantics(
            button: true,
            child: InkWell(
              key: const Key('retry-message'),
              onTap: onRetry,
              borderRadius: BorderRadius.circular(AppSpace.s),
              child: ConstrainedBox(
                constraints: const BoxConstraints(minHeight: AppSize.tapTarget),
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Padding(padding: EdgeInsets.only(top: 2), child: ScaledIcon(Icons.refresh, color: AppColors.error)),
                    const SizedBox(width: AppSpace.xs),
                    Flexible(child: Text(status!, style: theme.bodySmall!.copyWith(color: AppColors.error))),
                  ],
                ),
              ),
            ),
          )
        // Wrap, not Row: at 200% text the status moves under the time instead of breaking mid-word.
        : Wrap(
            alignment: WrapAlignment.end,
            crossAxisAlignment: WrapCrossAlignment.center,
            spacing: AppSpace.s,
            children: [
              Text(time, style: theme.bodySmall),
              if (icon != null)
                Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    ExcludeSemantics(child: ScaledIcon(icon, size: AppSize.icon * 0.75, color: AppColors.inkMuted)),
                    const SizedBox(width: AppSpace.xs),
                    Text(status!, style: theme.bodySmall),
                  ],
                ),
            ],
          );

    return Align(
      alignment: mine ? AlignmentDirectional.centerEnd : AlignmentDirectional.centerStart,
      child: FractionallySizedBox(
        widthFactor: 0.85,
        alignment: mine ? AlignmentDirectional.centerEnd : AlignmentDirectional.centerStart,
        child: Column(
          crossAxisAlignment: mine ? CrossAxisAlignment.end : CrossAxisAlignment.start,
          children: [
            bubble,
            Padding(padding: const EdgeInsets.only(top: AppSpace.xs), child: meta),
          ],
        ),
      ),
    );
  }
}
