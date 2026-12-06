import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'scaled_icon.dart';

/// The one main action on a screen: full width, 56dp tall, filled teal. Put it in the lower half of the screen.
///
/// While [busy] it shows a spinner, ignores taps and tells the screen reader it is loading, so a slow network
/// can't cause a double submit. With [onPressed] null it is disabled.
class PrimaryButton extends StatelessWidget {
  const PrimaryButton({super.key, required this.label, required this.onPressed, this.busy = false, this.icon, this.expand = true});

  final String label;
  final VoidCallback? onPressed;
  final bool busy;
  final IconData? icon;

  /// Full width (the default). False only beside another control, such as Send next to the chat box.
  final bool expand;

  @override
  Widget build(BuildContext context) => SizedBox(
        width: expand ? double.infinity : null,
        child: Semantics(
          button: true,
          enabled: onPressed != null && !busy,
          label: busy ? '$label, ${AppLocalizations.of(context).loadingLabel}' : label,
          excludeSemantics: true,
          child: FilledButton(
            onPressed: busy ? null : onPressed,
            style: busy
                ? FilledButton.styleFrom(
                    disabledBackgroundColor: AppColors.primary,
                    disabledForegroundColor: AppColors.onPrimary,
                  )
                : null,
            child: _ButtonContent(label: label, icon: icon, busy: busy, spinnerColor: AppColors.onPrimary),
          ),
        ),
      );
}

/// The second choice next to a [PrimaryButton]: full width, outlined, same height.
class SecondaryButton extends StatelessWidget {
  const SecondaryButton({super.key, required this.label, required this.onPressed, this.icon, this.busy = false});

  final String label;
  final VoidCallback? onPressed;
  final IconData? icon;
  final bool busy;

  @override
  Widget build(BuildContext context) => SizedBox(
        width: double.infinity,
        child: Semantics(
          button: true,
          enabled: onPressed != null && !busy,
          label: busy ? '$label, ${AppLocalizations.of(context).loadingLabel}' : label,
          excludeSemantics: true,
          child: OutlinedButton(
            onPressed: busy ? null : onPressed,
            child: _ButtonContent(label: label, icon: icon, busy: busy, spinnerColor: AppColors.primary),
          ),
        ),
      );
}

/// A small action in a sentence, a list row or the top bar (Change number, Report, Updates). At least 48dp.
/// [destructive] uses the error colour for Block, Delete and End this match.
class TextAction extends StatelessWidget {
  const TextAction({super.key, required this.label, required this.onPressed, this.icon, this.destructive = false, this.badge, this.badgeLabel});

  final String label;
  final VoidCallback? onPressed;
  final IconData? icon;
  final bool destructive;

  /// A short count after the label, e.g. "3" on Updates. [badgeLabel] is what the screen reader hears instead
  /// ("3 new"), so the button reads "Updates, 3 new".
  final String? badge;
  final String? badgeLabel;

  @override
  Widget build(BuildContext context) {
    final style = destructive ? TextButton.styleFrom(foregroundColor: AppColors.error) : null;
    final Widget text = badge == null
        ? Text(label, textAlign: TextAlign.start)
        : Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Flexible(child: Text(label, textAlign: TextAlign.start)),
              const SizedBox(width: AppSpace.xs),
              Container(
                constraints: const BoxConstraints(minWidth: AppSize.icon),
                padding: const EdgeInsets.symmetric(horizontal: AppSpace.xs + 2),
                decoration: BoxDecoration(color: AppColors.accentContainer, borderRadius: BorderRadius.circular(AppRadius.chip)),
                child: Text(
                  badge!,
                  textAlign: TextAlign.center,
                  style: Theme.of(context).textTheme.labelMedium!.copyWith(color: AppColors.onAccentContainer),
                ),
              ),
            ],
          );
    final button = icon == null
        ? TextButton(onPressed: onPressed, style: style, child: text)
        : TextButton.icon(onPressed: onPressed, style: style, icon: ScaledIcon(icon!), label: text);
    if (badge == null) return button;
    return Semantics(
      button: true,
      enabled: onPressed != null,
      label: '$label, ${badgeLabel ?? badge}',
      excludeSemantics: true,
      onTap: onPressed,
      child: button,
    );
  }
}

class _ButtonContent extends StatelessWidget {
  const _ButtonContent({required this.label, required this.icon, required this.busy, required this.spinnerColor});

  final String label;
  final IconData? icon;
  final bool busy;
  final Color spinnerColor;

  @override
  Widget build(BuildContext context) {
    final lead = busy
        ? SizedBox.square(
            dimension: AppSize.spinner,
            child: CircularProgressIndicator(strokeWidth: 3, color: spinnerColor),
          )
        : icon == null
            ? null
            : ScaledIcon(icon!);
    // The label wraps rather than clips at 200% text, so the button grows taller instead of cutting words.
    final text = Flexible(child: Text(label, textAlign: TextAlign.center));
    return Row(
      mainAxisSize: MainAxisSize.min,
      mainAxisAlignment: MainAxisAlignment.center,
      children: [if (lead != null) ...[lead, const SizedBox(width: AppSpace.s)], text],
    );
  }
}
