import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'scaled_icon.dart';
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
    this.stepLabel,
    this.onBack,
    this.topActions = const [],
    this.children = const [],
    this.primary,
    this.secondary,
    this.wrapActions = false,
    this.icon,
    this.announce = false,
  });

  final String title;

  /// A second heading line, e.g. the same question in the other language on the first-run screen.
  final String? subtitle;
  final String? body;

  /// (current, total) for the progress line; null hides it.
  final (int, int)? step;

  /// Replaces "Step N of M" under the bar, e.g. "Question 2 of 6".
  final String? stepLabel;
  final VoidCallback? onBack;
  final List<Widget> topActions;
  final List<Widget> children;

  /// The main action, usually a PrimaryButton.
  final Widget? primary;

  /// A second action under it, usually a SecondaryButton or TextAction.
  final Widget? secondary;

  /// For a tab's top bar (Updates and the language button): when the actions don't fit on one line, as at 200%
  /// text on a small phone, they wrap onto a second line instead of overflowing. The bar then grows to fit.
  final bool wrapActions;

  /// A large icon above the heading, for full-screen states such as no internet or maintenance (slice K).
  final IconData? icon;

  /// The heading and body are read aloud when the page appears (a live region), for states that replace what the
  /// member was looking at.
  final bool announce;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Scaffold(
      appBar: wrapActions
          ? null
          : AppBar(
              leading: onBack == null ? null : BackButton(onPressed: onBack),
              automaticallyImplyLeading: false,
              actions: [...topActions, const SizedBox(width: AppSpace.s)],
            ),
      body: SafeArea(
        child: Column(
          children: [
            if (wrapActions)
              ConstrainedBox(
                constraints: const BoxConstraints(minHeight: kToolbarHeight),
                child: Padding(
                  padding: const EdgeInsets.symmetric(horizontal: AppSpace.s),
                  child: Row(
                    children: [
                      if (onBack != null) BackButton(onPressed: onBack),
                      Expanded(
                        child: Wrap(
                          alignment: WrapAlignment.end,
                          crossAxisAlignment: WrapCrossAlignment.center,
                          children: topActions,
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            Expanded(
              child: SingleChildScrollView(
                padding: const EdgeInsets.fromLTRB(AppSpace.screen, AppSpace.s, AppSpace.screen, AppSpace.xl),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    if (step != null) ...[
                      StepProgress(current: step!.$1, total: step!.$2, label: stepLabel),
                      const SizedBox(height: AppSpace.xl),
                    ],
                    if (icon != null) ...[
                      ExcludeSemantics(child: Icon(icon, size: AppSize.iconLarge, color: AppColors.primary)),
                      const SizedBox(height: AppSpace.l),
                    ],
                    Semantics(
                      liveRegion: announce ? true : null,
                      container: announce,
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: [
                          Semantics(header: true, child: Text(title, style: text.headlineSmall)),
                          if (subtitle != null) ...[
                            const SizedBox(height: AppSpace.xs),
                            Semantics(header: true, child: Text(subtitle!, style: text.headlineSmall!.copyWith(color: AppColors.inkMuted))),
                          ],
                          if (body != null) ...[
                            const SizedBox(height: AppSpace.m),
                            Text(body!, style: text.bodyLarge),
                          ],
                        ],
                      ),
                    ),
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

/// Text the member should read in full, such as a consent text or a message from our team, in a white card.
class QuoteCard extends StatelessWidget {
  const QuoteCard({super.key, required this.text, this.textKey});

  final String text;
  final Key? textKey;

  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.all(AppSpace.l),
        decoration: BoxDecoration(
          color: AppColors.surface,
          borderRadius: BorderRadius.circular(AppRadius.input),
          border: Border.all(color: AppColors.divider),
        ),
        child: Text(text, key: textKey, style: Theme.of(context).textTheme.bodyLarge),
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

/// One thing the member must add, such as a document or a selfie: a tick when it is done, otherwise a tip and the
/// buttons that add it. Read by TalkBack as one group.
class UploadSlot extends StatelessWidget {
  const UploadSlot({super.key, required this.label, required this.done, this.tip, this.actions = const []});

  final String label;
  final bool done;
  final String? tip;

  /// Usually SecondaryButtons; hidden once the slot is done.
  final List<Widget> actions;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final l10n = AppLocalizations.of(context);
    return Container(
      padding: const EdgeInsets.all(AppSpace.l),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.input),
        border: Border.all(color: done ? AppColors.success : AppColors.divider, width: done ? AppSize.outlineWidth : AppSize.hairline),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          MergeSemantics(
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                ExcludeSemantics(
                  child: ScaledIcon(
                    done ? Icons.check_circle : Icons.radio_button_unchecked,
                    color: done ? AppColors.success : AppColors.outline,
                  ),
                ),
                const SizedBox(width: AppSpace.m),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(label, style: text.titleMedium),
                      if (done)
                        Text(l10n.documentAdded, style: text.bodyLarge!.copyWith(color: AppColors.success))
                      else if (tip != null)
                        Text(tip!, style: text.bodyMedium),
                    ],
                  ),
                ),
              ],
            ),
          ),
          if (!done)
            for (final a in actions) ...[const SizedBox(height: AppSpace.m), a],
        ],
      ),
    );
  }
}

/// A file the member is about to send: the photo itself, or a card for a PDF. Shown only on secure screens.
class FilePreview extends StatelessWidget {
  const FilePreview({super.key, required this.bytes, required this.isPdf});

  final Uint8List bytes;
  final bool isPdf;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final box = BoxDecoration(
      color: AppColors.muted,
      borderRadius: BorderRadius.circular(AppRadius.photo),
      border: Border.all(color: AppColors.divider),
    );
    if (isPdf) {
      return Container(
        padding: const EdgeInsets.all(AppSpace.xl),
        decoration: box,
        // Icon above the words, so a long Telugu word gets the full width and never breaks.
        child: Column(
          children: [
            const ExcludeSemantics(child: ScaledIcon(Icons.picture_as_pdf_outlined, size: AppSize.iconLarge, color: AppColors.primary)),
            const SizedBox(height: AppSpace.m),
            Text(l10n.previewPdf, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
          ],
        ),
      );
    }
    return Semantics(
      image: true,
      label: l10n.previewImageLabel,
      child: Container(
        decoration: box,
        clipBehavior: Clip.antiAlias,
        constraints: const BoxConstraints(maxHeight: 420),
        child: Image.memory(
          bytes,
          fit: BoxFit.contain,
          gaplessPlayback: true,
          excludeFromSemantics: true,
          // A file that can't be drawn still goes to the reviewer; show a plain picture icon instead.
          errorBuilder: (_, _, _) => const SizedBox(
            height: 200,
            child: Center(child: ScaledIcon(Icons.image_outlined, size: AppSize.iconLarge, color: AppColors.inkMuted)),
          ),
        ),
      ),
    );
  }
}
