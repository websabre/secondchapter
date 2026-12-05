import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'scaled_icon.dart';

/// One plan to choose. The price is the biggest text; under it what the price means (GST, renewal), then
/// what it unlocks. Behaves like a radio button: selected shows a teal border and a tick.
/// The payment method is not part of the card (checkpoint 1 decision 2): the screen pays through whichever
/// payment component it is given.
class PlanCard extends StatelessWidget {
  const PlanCard({
    super.key,
    required this.name,
    required this.price,
    required this.priceNote,
    this.features = const [],
    required this.selected,
    required this.onTap,
  });

  final String name;

  /// Already formatted, GST included, e.g. "₹499".
  final String price;

  /// e.g. "a month, GST included. Renews monthly until you stop it."
  final String priceNote;
  final List<String> features;
  final bool selected;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Semantics(
      inMutuallyExclusiveGroup: true,
      checked: selected,
      button: true,
      child: Material(
        color: selected ? AppColors.primaryContainer : AppColors.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(AppRadius.card),
          side: BorderSide(
            color: selected ? AppColors.primary : AppColors.outline,
            width: selected ? AppSize.focusWidth : AppSize.hairline,
          ),
        ),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.all(AppSpace.l),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(child: Text(name, style: text.titleMedium)),
                    ExcludeSemantics(
                      child: Icon(
                        selected ? Icons.check_circle : Icons.radio_button_unchecked,
                        color: selected ? AppColors.primary : AppColors.outline,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: AppSpace.xs),
                Text(price, style: text.headlineSmall),
                Text(priceNote, style: text.bodySmall!.copyWith(color: selected ? AppColors.onPrimaryContainer : AppColors.inkMuted)),
                if (features.isNotEmpty) const SizedBox(height: AppSpace.m),
                for (final f in features)
                  Padding(
                    padding: const EdgeInsets.only(top: AppSpace.xs),
                    child: Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const ExcludeSemantics(child: ScaledIcon(Icons.check, color: AppColors.primary)),
                        const SizedBox(width: AppSpace.s),
                        Expanded(child: Text(f, style: text.bodyLarge)),
                      ],
                    ),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// English or Telugu (Hindi next). Each language is written in its own script, so people find theirs even
/// when the app is in the other language. [compact] is the top-bar form: one button naming the other language.
class LanguageSwitch extends StatelessWidget {
  const LanguageSwitch({super.key, required this.current, required this.onChanged, this.compact = false, this.keyPrefix = 'language-'});

  /// 'en' or 'te'; null when nothing is chosen yet (first run).
  final String? current;
  final ValueChanged<String> onChanged;
  final bool compact;

  /// Key of each full-size choice is keyPrefix + code.
  final String keyPrefix;

  static const languages = ['en', 'te'];

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    String name(String code) => code == 'te' ? l10n.languageTelugu : l10n.languageEnglish;
    if (compact) {
      final other = current == 'te' ? 'en' : 'te';
      return Semantics(
        button: true,
        label: l10n.switchLanguageHint,
        excludeSemantics: true,
        child: TextButton.icon(
          key: const Key('switch-language'),
          onPressed: () => onChanged(other),
          icon: const ScaledIcon(Icons.translate),
          label: Text(name(other)),
        ),
      );
    }
    final text = Theme.of(context).textTheme;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        for (final code in languages) ...[
          if (code != languages.first) const SizedBox(height: AppSpace.m),
          Semantics(
            inMutuallyExclusiveGroup: true,
            checked: code == current,
            button: true,
            child: Material(
              color: code == current ? AppColors.primaryContainer : AppColors.surface,
              shape: RoundedRectangleBorder(
                borderRadius: BorderRadius.circular(AppRadius.card),
                side: BorderSide(
                  color: code == current ? AppColors.primary : AppColors.outline,
                  width: code == current ? AppSize.focusWidth : AppSize.hairline,
                ),
              ),
              clipBehavior: Clip.antiAlias,
              child: InkWell(
                key: Key('$keyPrefix$code'),
                onTap: () => onChanged(code),
                child: ConstrainedBox(
                  constraints: const BoxConstraints(minHeight: AppSize.button + AppSpace.l),
                  child: Padding(
                    padding: const EdgeInsets.symmetric(horizontal: AppSpace.screen, vertical: AppSpace.m),
                    child: Row(
                      children: [
                        Expanded(child: Text(name(code), style: text.titleLarge)),
                        ExcludeSemantics(
                          child: Icon(
                            code == current ? Icons.check_circle : Icons.radio_button_unchecked,
                            color: code == current ? AppColors.primary : AppColors.outline,
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            ),
          ),
        ],
      ],
    );
  }
}

/// Where the member is in a multi-step flow (onboarding, verification, Chapter Card): "Step 2 of 5" and a bar.
/// Progress is saved at every step, so this also tells a returning member where they left off.
class StepProgress extends StatelessWidget {
  const StepProgress({super.key, required this.current, required this.total, this.label});

  final int current;
  final int total;

  /// Replaces "Step N of M", e.g. "Question 2 of 6".
  final String? label;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final label = this.label ?? l10n.stepProgress(current, total);
    return Semantics(
      label: label,
      excludeSemantics: true,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(label, style: Theme.of(context).textTheme.labelMedium!.copyWith(color: AppColors.inkMuted)),
          const SizedBox(height: AppSpace.s),
          ClipRRect(
            borderRadius: BorderRadius.circular(AppSize.progressBar),
            child: LinearProgressIndicator(value: total == 0 ? 0 : current / total, minHeight: AppSize.progressBar),
          ),
        ],
      ),
    );
  }
}
