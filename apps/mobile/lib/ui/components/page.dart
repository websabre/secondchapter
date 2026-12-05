import 'package:material_ui/material_ui.dart';

import '../tokens.dart';
import 'choices.dart';

/// One task per screen. Top bar with Back and the language button; optional "Step N of M"; the question as the
/// only heading; a short line of help; the content (scrolls); and the main action pinned at the bottom, in
/// reach of the thumb. Used by onboarding, sign-in and every other single-task screen.
class StepPage extends StatelessWidget {
  const StepPage({
    super.key,
    required this.title,
    this.subtitle,
    this.body,
    this.step,
    this.onBack,
    this.topActions = const [],
    this.children = const [],
    this.primary,
    this.secondary,
  });

  final String title;

  /// A second heading line, e.g. the same question in the other language on the first-run screen.
  final String? subtitle;
  final String? body;

  /// (current, total) for the progress line; null hides it.
  final (int, int)? step;
  final VoidCallback? onBack;
  final List<Widget> topActions;
  final List<Widget> children;

  /// The main action, usually a PrimaryButton.
  final Widget? primary;

  /// A second action under it, usually a SecondaryButton or TextAction.
  final Widget? secondary;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Scaffold(
      appBar: AppBar(
        leading: onBack == null ? null : BackButton(onPressed: onBack),
        automaticallyImplyLeading: false,
        actions: [...topActions, const SizedBox(width: AppSpace.s)],
      ),
      body: SafeArea(
        child: Column(
          children: [
            Expanded(
              child: SingleChildScrollView(
                padding: const EdgeInsets.fromLTRB(AppSpace.screen, AppSpace.s, AppSpace.screen, AppSpace.xl),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    if (step != null) ...[
                      StepProgress(current: step!.$1, total: step!.$2),
                      const SizedBox(height: AppSpace.xl),
                    ],
                    Semantics(header: true, child: Text(title, style: text.headlineSmall)),
                    if (subtitle != null) ...[
                      const SizedBox(height: AppSpace.xs),
                      Semantics(header: true, child: Text(subtitle!, style: text.headlineSmall!.copyWith(color: AppColors.inkMuted))),
                    ],
                    if (body != null) ...[
                      const SizedBox(height: AppSpace.m),
                      Text(body!, style: text.bodyLarge),
                    ],
                    const SizedBox(height: AppSpace.xl),
                    ...children,
                  ],
                ),
              ),
            ),
            if (primary != null || secondary != null)
              Padding(
                padding: const EdgeInsets.fromLTRB(AppSpace.screen, AppSpace.s, AppSpace.screen, AppSpace.xl),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    ?primary,
                    if (primary != null && secondary != null) const SizedBox(height: AppSpace.m),
                    ?secondary,
                  ],
                ),
              ),
          ],
        ),
      ),
    );
  }
}

/// A short promise or fact with its icon, for lists like the Welcome trust points.
class IconLine extends StatelessWidget {
  const IconLine({super.key, required this.icon, required this.text});

  final IconData icon;
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: AppSpace.l),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              padding: const EdgeInsets.all(AppSpace.s),
              decoration: const BoxDecoration(color: AppColors.primaryContainer, shape: BoxShape.circle),
              child: ExcludeSemantics(child: Icon(icon, color: AppColors.onPrimaryContainer)),
            ),
            const SizedBox(width: AppSpace.l),
            Expanded(
              child: Padding(
                padding: const EdgeInsets.only(top: AppSpace.xs),
                child: Text(text, style: Theme.of(context).textTheme.bodyLarge),
              ),
            ),
          ],
        ),
      );
}

/// A tick box with its words as one large tap target. Never ticked in advance by the app.
class CheckRow extends StatelessWidget {
  const CheckRow({super.key, required this.label, required this.value, required this.onChanged});

  final String label;
  final bool value;
  final ValueChanged<bool> onChanged;

  @override
  Widget build(BuildContext context) => Material(
        color: AppColors.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(AppRadius.input),
          side: BorderSide(color: value ? AppColors.primary : AppColors.outline, width: value ? AppSize.focusWidth : AppSize.hairline),
        ),
        clipBehavior: Clip.antiAlias,
        child: CheckboxListTile(
          value: value,
          onChanged: (v) => onChanged(v ?? false),
          controlAffinity: ListTileControlAffinity.leading,
          contentPadding: const EdgeInsets.symmetric(horizontal: AppSpace.s, vertical: AppSpace.xs),
          title: Text(label, style: Theme.of(context).textTheme.bodyLarge),
        ),
      );
}
