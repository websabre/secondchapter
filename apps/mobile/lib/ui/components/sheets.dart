import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'scaled_icon.dart';

/// A bottom sheet with a drag handle, an optional icon, a title, plain-words body, any content and actions
/// stacked full width at the bottom. Scrolls when the text is large.
class AppBottomSheet extends StatelessWidget {
  const AppBottomSheet({super.key, required this.title, this.icon, this.body, this.child, this.actions = const []});

  final String title;
  final IconData? icon;
  final String? body;
  final Widget? child;
  final List<Widget> actions;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return SafeArea(
      top: false,
      child: SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(AppSpace.screen, 0, AppSpace.screen, AppSpace.xl),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (icon != null) ...[
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: ExcludeSemantics(child: Icon(icon, size: AppSize.iconLarge, color: AppColors.primary)),
              ),
              const SizedBox(height: AppSpace.m),
            ],
            Semantics(header: true, child: Text(title, style: text.titleLarge)),
            if (body != null) ...[
              const SizedBox(height: AppSpace.m),
              Text(body!, style: text.bodyLarge),
            ],
            if (child != null) ...[
              const SizedBox(height: AppSpace.l),
              child!,
            ],
            if (actions.isNotEmpty) const SizedBox(height: AppSpace.xl),
            for (var i = 0; i < actions.length; i++) ...[
              if (i > 0) const SizedBox(height: AppSpace.m),
              actions[i],
            ],
          ],
        ),
      ),
    );
  }
}

Future<T?> showAppBottomSheet<T>(
  BuildContext context, {
  required String title,
  IconData? icon,
  String? body,
  Widget? child,
  List<Widget> actions = const [],
}) =>
    showModalBottomSheet<T>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      sheetAnimationStyle: AnimationStyle(duration: AppMotion.of(context), reverseDuration: AppMotion.of(context)),
      builder: (_) => AppBottomSheet(title: title, icon: icon, body: body, actions: actions, child: child),
    );

/// Asks before anything that can't be undone, in plain words: what happens, as a short list, then a clear
/// "Yes, …" button and Cancel. [destructive] colours the confirm button as a warning.
class ConfirmDialog extends StatelessWidget {
  const ConfirmDialog({
    super.key,
    required this.title,
    required this.consequences,
    required this.confirmLabel,
    this.cancelLabel,
    this.destructive = false,
    this.confirmKey = const Key('confirm-yes'),
  });

  final String title;

  /// Lets a screen keep the key its tests already use (Block keeps `block-yes`).
  final Key confirmKey;

  /// One short sentence each: "Your profile is deleted within 24 hours."
  final List<String> consequences;
  final String confirmLabel;
  final String? cancelLabel;
  final bool destructive;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final l10n = AppLocalizations.of(context);
    return AlertDialog(
      scrollable: true,
      insetPadding: const EdgeInsets.symmetric(horizontal: AppSpace.screen, vertical: AppSpace.xl),
      title: Semantics(header: true, child: Text(title)),
      content: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (final c in consequences)
            Padding(
              padding: const EdgeInsets.only(bottom: AppSpace.m),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Padding(
                    padding: const EdgeInsets.only(top: AppSpace.xs),
                    child: ExcludeSemantics(
                      child: ScaledIcon(destructive ? Icons.warning_amber_outlined : Icons.info_outline, color: destructive ? AppColors.error : AppColors.primary),
                    ),
                  ),
                  const SizedBox(width: AppSpace.m),
                  Expanded(child: Text(c, style: text.bodyLarge)),
                ],
              ),
            ),
        ],
      ),
      actionsPadding: const EdgeInsets.fromLTRB(AppSpace.xl, 0, AppSpace.xl, AppSpace.xl),
      actions: [
        Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            FilledButton(
              key: confirmKey,
              style: destructive ? FilledButton.styleFrom(backgroundColor: AppColors.error, foregroundColor: AppColors.onPrimary) : null,
              onPressed: () => Navigator.of(context).pop(true),
              child: Text(confirmLabel, textAlign: TextAlign.center),
            ),
            const SizedBox(height: AppSpace.m),
            OutlinedButton(
              key: const Key('confirm-cancel'),
              onPressed: () => Navigator.of(context).pop(false),
              child: Text(cancelLabel ?? l10n.cancelButton, textAlign: TextAlign.center),
            ),
          ],
        ),
      ],
    );
  }
}

/// Shows a [ConfirmDialog]; true only when the member chose the confirm button.
Future<bool> showConfirmDialog(
  BuildContext context, {
  required String title,
  required List<String> consequences,
  required String confirmLabel,
  String? cancelLabel,
  bool destructive = false,
  Key confirmKey = const Key('confirm-yes'),
}) async =>
    await showDialog<bool>(
      context: context,
      animationStyle: AnimationStyle(duration: AppMotion.of(context), reverseDuration: AppMotion.of(context)),
      builder: (_) => ConfirmDialog(
        title: title,
        consequences: consequences,
        confirmLabel: confirmLabel,
        cancelLabel: cancelLabel,
        destructive: destructive,
        confirmKey: confirmKey,
      ),
    ) ??
    false;
