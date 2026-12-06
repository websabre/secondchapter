import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'buttons.dart';
import 'feedback.dart';
import 'scaled_icon.dart';
import 'sheets.dart';

/// Large choice rows, one per option, each a full-width tap target: radio buttons, or tick boxes when
/// [multiple]. Keys are `$keyPrefix` plus the value. [isEnabled] can switch single options off (e.g. at a limit).
class OptionList extends StatelessWidget {
  const OptionList({
    super.key,
    required this.options,
    required this.selected,
    required this.onChanged,
    this.multiple = false,
    this.keyPrefix = 'opt-',
    this.isEnabled,
  });

  /// (value, label) pairs, in order.
  final List<(String, String)> options;
  final Set<String> selected;

  /// Called with the value tapped: for a single choice it becomes the answer, for [multiple] it toggles.
  final ValueChanged<String> onChanged;
  final bool multiple;
  final String keyPrefix;
  final bool Function(String value)? isEnabled;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    Widget frame(String value, Widget tile) {
      final on = selected.contains(value);
      return Padding(
        padding: const EdgeInsets.only(bottom: AppSpace.s),
        child: Material(
          color: AppColors.surface,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(AppRadius.input),
            side: BorderSide(color: on ? AppColors.primary : AppColors.outline, width: on ? AppSize.focusWidth : AppSize.hairline),
          ),
          clipBehavior: Clip.antiAlias,
          child: tile,
        ),
      );
    }

    const padding = EdgeInsets.symmetric(horizontal: AppSpace.s, vertical: AppSpace.xs);
    if (multiple) {
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (final (value, label) in options)
            frame(
              value,
              CheckboxListTile(
                key: Key('$keyPrefix$value'),
                value: selected.contains(value),
                enabled: isEnabled?.call(value) ?? true,
                controlAffinity: ListTileControlAffinity.leading,
                contentPadding: padding,
                title: Text(label, style: text.bodyLarge),
                onChanged: (_) => onChanged(value),
              ),
            ),
        ],
      );
    }
    return RadioGroup<String>(
      groupValue: selected.isEmpty ? null : selected.first,
      onChanged: (v) {
        if (v != null) onChanged(v);
      },
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (final (value, label) in options)
            frame(
              value,
              RadioListTile<String>(
                key: Key('$keyPrefix$value'),
                value: value,
                enabled: isEnabled?.call(value) ?? true,
                contentPadding: padding,
                title: Text(label, style: text.bodyLarge),
              ),
            ),
        ],
      ),
    );
  }
}

/// A field that looks like an input but chooses from a list in a sheet, for lists too long for a row of buttons
/// (cities). The label sits above, like InputField; TalkBack reads "City, Hyderabad, button".
class PickerField extends StatelessWidget {
  const PickerField({
    super.key,
    required this.label,
    required this.options,
    required this.value,
    required this.onChanged,
    this.helper,
    this.hint,
    this.fieldKey,
  });

  final String label;
  final List<(String, String)> options;
  final String? value;
  final ValueChanged<String> onChanged;
  final String? helper;
  final String? hint;
  final Key? fieldKey;

  Future<void> _open(BuildContext context) async {
    final chosen = await showAppBottomSheet<String>(
      context,
      title: label,
      child: Builder(
        builder: (sheet) => OptionList(
          options: options,
          selected: {?value},
          keyPrefix: 'pick-',
          onChanged: (v) => Navigator.of(sheet).pop(v),
        ),
      ),
    );
    if (chosen != null) onChanged(chosen);
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final shown = options.where((o) => o.$1 == value).map((o) => o.$2).firstOrNull;
    return MergeSemantics(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(label, style: text.titleMedium),
          const SizedBox(height: AppSpace.s),
          InkWell(
            key: fieldKey,
            borderRadius: BorderRadius.circular(AppRadius.input),
            onTap: () => _open(context),
            child: InputDecorator(
              decoration: InputDecoration(
                helperText: helper,
                suffixIcon: const ExcludeSemantics(child: Icon(Icons.expand_more)),
              ),
              child: Text(shown ?? hint ?? '', style: text.bodyLarge!.copyWith(color: shown == null ? AppColors.inkMuted : null)),
            ),
          ),
        ],
      ),
    );
  }
}

/// A row on a hub screen: a title, its state in words (never colour alone) and a chevron. [attention] adds a
/// warning icon beside the state, for "Needs a change". [icon] leads the row (decorative: the title says it all).
/// [destructive] draws the title in red, for Delete my account.
class SectionRow extends StatelessWidget {
  const SectionRow({
    super.key,
    required this.title,
    required this.onTap,
    this.state,
    this.attention = false,
    this.icon,
    this.destructive = false,
  });

  final String title;
  final String? state;
  final bool attention;
  final IconData? icon;
  final bool destructive;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpace.m),
      child: Material(
        color: AppColors.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(AppRadius.card),
          side: BorderSide(color: attention ? AppColors.accent : AppColors.divider, width: attention ? AppSize.outlineWidth : AppSize.hairline),
        ),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: onTap,
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: AppSize.button),
            child: Padding(
              padding: const EdgeInsets.all(AppSpace.l),
              child: Row(
                children: [
                  if (icon != null) ...[
                    ExcludeSemantics(child: ScaledIcon(icon!, color: destructive ? AppColors.error : AppColors.primary)),
                    const SizedBox(width: AppSpace.m),
                  ],
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(title, style: destructive ? text.titleMedium!.copyWith(color: AppColors.error) : text.titleMedium),
                        if (state != null) ...[
                          const SizedBox(height: AppSpace.xs),
                          Row(
                            children: [
                              if (attention) ...[
                                const ExcludeSemantics(child: ScaledIcon(Icons.error_outline, color: AppColors.accent)),
                                const SizedBox(width: AppSpace.xs),
                              ],
                              Expanded(child: Text(state!, style: text.bodyMedium!.copyWith(color: attention ? AppColors.onAccentContainer : AppColors.inkMuted))),
                            ],
                          ),
                        ],
                      ],
                    ),
                  ),
                  const SizedBox(width: AppSpace.s),
                  const ExcludeSemantics(child: ScaledIcon(Icons.chevron_right, color: AppColors.inkMuted)),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// "Who sees this": the Reveal Ladder step at which an answer becomes visible, with Change to pick another in a
/// sheet. [rungLabels] are the five plain-words choices (rung_0 … rung_4). [lockedReason] replaces Change with
/// the reason the step can't be changed (marital status).
class RungChooser extends StatelessWidget {
  const RungChooser({super.key, required this.rung, required this.rungLabels, this.onChanged, this.lockedReason, this.title, this.changeKey});

  final int rung;
  final List<String> rungLabels;
  final ValueChanged<int>? onChanged;
  final String? lockedReason;

  /// Overrides "Who sees this", e.g. with the question on the Who sees what screen.
  final String? title;
  final Key? changeKey;

  Future<void> _open(BuildContext context) async {
    final l10n = AppLocalizations.of(context);
    final chosen = await showAppBottomSheet<int>(
      context,
      title: l10n.rungSheetTitle,
      icon: Icons.visibility_outlined,
      child: Builder(
        builder: (sheet) => OptionList(
          options: [for (var r = 0; r < rungLabels.length; r++) ('$r', rungLabels[r])],
          selected: {'$rung'},
          keyPrefix: 'rung-option-',
          onChanged: (v) => Navigator.of(sheet).pop(int.parse(v)),
        ),
      ),
    );
    if (chosen != null) onChanged?.call(chosen);
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final locked = lockedReason != null;
    return Container(
      padding: const EdgeInsets.all(AppSpace.l),
      decoration: BoxDecoration(
        color: AppColors.primaryContainer.withValues(alpha: 0.5),
        borderRadius: BorderRadius.circular(AppRadius.input),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          MergeSemantics(
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                ExcludeSemantics(child: ScaledIcon(locked ? Icons.lock_outline : Icons.visibility_outlined, color: AppColors.onPrimaryContainer)),
                const SizedBox(width: AppSpace.m),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(title ?? l10n.rungWhoSees, style: text.titleSmall!.copyWith(color: AppColors.onPrimaryContainer)),
                      Text(locked ? lockedReason! : rungLabels[rung.clamp(0, rungLabels.length - 1)], style: text.bodyLarge),
                    ],
                  ),
                ),
              ],
            ),
          ),
          if (!locked) ...[
            const SizedBox(height: AppSpace.s),
            Align(
              alignment: AlignmentDirectional.centerEnd,
              child: TextAction(key: changeKey, label: l10n.rungChange, icon: Icons.edit_outlined, onPressed: () => _open(context)),
            ),
          ],
        ],
      ),
    );
  }
}

/// The review state of something a person checks (a photo, the one line), in words with an icon. A rejection
/// shows its reason; [action] carries the appeal.
class ModerationBanner extends StatelessWidget {
  const ModerationBanner({super.key, required this.status, required this.statusLabel, this.reason, this.child});

  /// pending, approved, rejected or appealed.
  final String status;
  final String statusLabel;
  final String? reason;

  /// Extra content under the words, such as the appeal note and button.
  final Widget? child;

  @override
  Widget build(BuildContext context) {
    final kind = switch (status) {
      'approved' => BannerKind.success,
      'rejected' => BannerKind.warning,
      _ => BannerKind.info,
    };
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Semantics(
          liveRegion: true,
          child: AppBanner(kind: kind, title: reason == null ? null : statusLabel, message: reason ?? statusLabel),
        ),
        if (child != null) ...[const SizedBox(height: AppSpace.m), child!],
      ],
    );
  }
}

/// A question and its answer, read together: used on the preview to list what a match can see.
class FieldRow extends StatelessWidget {
  const FieldRow({super.key, required this.label, required this.value});

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return MergeSemantics(
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: AppSpace.s),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(label, style: text.bodyMedium!.copyWith(color: AppColors.inkMuted)),
            Text(value, style: text.bodyLarge),
          ],
        ),
      ),
    );
  }
}

/// A section title in a long list (the Me tab), read as a heading.
class SectionHeading extends StatelessWidget {
  const SectionHeading({super.key, required this.title});

  final String title;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(top: AppSpace.l, bottom: AppSpace.s),
        child: Semantics(header: true, child: Text(title, style: Theme.of(context).textTheme.titleLarge)),
      );
}

/// A labelled on/off row, at least 48dp, with an optional helper line. The label, helper and state read as one:
/// "Unlock with fingerprint, switch, on". Tapping anywhere on the row switches it.
class SwitchRow extends StatelessWidget {
  const SwitchRow({super.key, required this.title, required this.value, required this.onChanged, this.helper});

  final String title;
  final String? helper;
  final bool value;
  final ValueChanged<bool>? onChanged;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpace.m),
      child: MergeSemantics(
        child: Material(
          color: AppColors.surface,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(AppRadius.card),
            side: const BorderSide(color: AppColors.divider),
          ),
          clipBehavior: Clip.antiAlias,
          child: InkWell(
            onTap: onChanged == null ? null : () => onChanged!(!value),
            child: ConstrainedBox(
              constraints: const BoxConstraints(minHeight: AppSize.button),
              child: Padding(
                padding: const EdgeInsets.symmetric(horizontal: AppSpace.l, vertical: AppSpace.m),
                child: Row(
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(title, style: text.titleMedium),
                          if (helper != null) ...[
                            const SizedBox(height: AppSpace.xs),
                            Text(helper!, style: text.bodyMedium!.copyWith(color: AppColors.inkMuted)),
                          ],
                        ],
                      ),
                    ),
                    const SizedBox(width: AppSpace.s),
                    Switch(value: value, onChanged: onChanged),
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
