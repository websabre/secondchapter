import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'scaled_icon.dart';
import 'buttons.dart';

/// Nothing to show yet: an icon, what is going on in plain words, and what the member can do about it.
class EmptyState extends StatelessWidget {
  const EmptyState({super.key, required this.icon, required this.title, this.body, this.actionLabel, this.onAction});

  final IconData icon;
  final String title;
  final String? body;
  final String? actionLabel;
  final VoidCallback? onAction;

  @override
  Widget build(BuildContext context) => _StateLayout(
        icon: icon,
        iconColor: AppColors.primary,
        title: title,
        body: body,
        action: actionLabel == null ? null : SecondaryButton(label: actionLabel!, onPressed: onAction),
      );
}

/// Something failed to load. Says what happened without blaming anyone, and offers Try again.
class ErrorState extends StatelessWidget {
  const ErrorState({super.key, required this.message, required this.onRetry, this.title, this.offline = false});

  /// What happened and what to do, e.g. the errorNetwork copy.
  final String message;
  final VoidCallback onRetry;
  final String? title;

  /// Shows a "no connection" icon instead of the general one.
  final bool offline;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return _StateLayout(
      icon: offline ? Icons.wifi_off : Icons.error_outline,
      iconColor: AppColors.error,
      title: title ?? l10n.errorStateTitle,
      body: message,
      live: true,
      action: PrimaryButton(key: const Key('retry'), label: l10n.tryAgain, onPressed: onRetry),
    );
  }
}

class _StateLayout extends StatelessWidget {
  const _StateLayout({required this.icon, required this.iconColor, required this.title, this.body, this.action, this.live = false});

  final IconData icon;
  final Color iconColor;
  final String title;
  final String? body;
  final Widget? action;
  final bool live;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: AppSpace.screen, vertical: AppSpace.xxl),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          ExcludeSemantics(child: Icon(icon, size: AppSize.iconLarge, color: iconColor)),
          const SizedBox(height: AppSpace.l),
          Semantics(
            liveRegion: live,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Semantics(header: true, child: Text(title, style: text.titleLarge, textAlign: TextAlign.center)),
                if (body != null) ...[
                  const SizedBox(height: AppSpace.s),
                  Text(body!, style: text.bodyLarge, textAlign: TextAlign.center),
                ],
              ],
            ),
          ),
          if (action != null) ...[const SizedBox(height: AppSpace.xl), action!],
        ],
      ),
    );
  }
}

enum SkeletonShape { card, list }

/// A still placeholder while content loads. It doesn't shimmer: movement distracts, and it would ignore the
/// phone's reduce-motion setting. The screen reader hears "Loading" once.
class LoadingSkeleton extends StatelessWidget {
  const LoadingSkeleton({super.key, this.shape = SkeletonShape.list, this.rows = 3});

  final SkeletonShape shape;
  final int rows;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    Widget bar(double widthFactor, double height) => FractionallySizedBox(
          alignment: AlignmentDirectional.centerStart,
          widthFactor: widthFactor,
          child: Container(
            height: height,
            decoration: BoxDecoration(color: AppColors.muted, borderRadius: BorderRadius.circular(AppSpace.s)),
          ),
        );
    final content = switch (shape) {
      SkeletonShape.card => Container(
          padding: const EdgeInsets.all(AppSpace.l),
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(AppRadius.card),
            border: Border.all(color: AppColors.divider),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              AspectRatio(
                aspectRatio: 4 / 5,
                child: DecoratedBox(
                  decoration: BoxDecoration(color: AppColors.muted, borderRadius: BorderRadius.circular(AppRadius.photo)),
                ),
              ),
              const SizedBox(height: AppSpace.l),
              bar(0.6, AppType.title),
              const SizedBox(height: AppSpace.s),
              bar(0.4, AppType.body),
            ],
          ),
        ),
      SkeletonShape.list => Column(
          children: [
            for (var i = 0; i < rows; i++)
              Padding(
                padding: const EdgeInsets.symmetric(vertical: AppSpace.m),
                child: Row(
                  children: [
                    Container(
                      width: AppSize.button,
                      height: AppSize.button,
                      decoration: const BoxDecoration(color: AppColors.muted, shape: BoxShape.circle),
                    ),
                    const SizedBox(width: AppSpace.l),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [bar(0.7, AppType.body), const SizedBox(height: AppSpace.s), bar(0.45, AppType.small)],
                      ),
                    ),
                  ],
                ),
              ),
          ],
        ),
    };
    return Semantics(label: l10n.loadingLabel, excludeSemantics: true, child: content);
  }
}

enum BannerKind { info, warning, success, error }

/// A message inside a screen: the pilot, a safety note in chat, "results stay in your state". Icon plus words,
/// never colour alone. Optional action button and optional dismiss.
class AppBanner extends StatelessWidget {
  const AppBanner({super.key, required this.kind, required this.message, this.title, this.actionLabel, this.onAction, this.onDismiss, this.dismissLabel});

  final BannerKind kind;
  final String message;
  final String? title;
  final String? actionLabel;
  final VoidCallback? onAction;
  final VoidCallback? onDismiss;

  /// Screen reader name of the dismiss button (e.g. the Close copy). Required with [onDismiss].
  final String? dismissLabel;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final (icon, bg, fg) = switch (kind) {
      BannerKind.info => (Icons.info_outline, AppColors.primaryContainer, AppColors.onPrimaryContainer),
      BannerKind.warning => (Icons.warning_amber_outlined, AppColors.warningContainer, AppColors.onWarningContainer),
      BannerKind.success => (Icons.check_circle_outline, AppColors.successContainer, AppColors.onSuccessContainer),
      BannerKind.error => (Icons.error_outline, AppColors.errorContainer, AppColors.onErrorContainer),
    };
    return Container(
      padding: const EdgeInsets.fromLTRB(AppSpace.l, AppSpace.l, AppSpace.s, AppSpace.l),
      decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(AppRadius.input)),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          ExcludeSemantics(child: ScaledIcon(icon, color: fg)),
          const SizedBox(width: AppSpace.m),
          Expanded(
            child: Padding(
              padding: const EdgeInsets.only(right: AppSpace.s),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  if (title != null) ...[
                    Text(title!, style: text.titleMedium!.copyWith(color: fg)),
                    const SizedBox(height: AppSpace.xs),
                  ],
                  Text(message, style: text.bodyLarge!.copyWith(color: fg)),
                  if (actionLabel != null)
                    Padding(
                      padding: const EdgeInsets.only(top: AppSpace.s),
                      child: TextButton(
                        onPressed: onAction,
                        style: TextButton.styleFrom(foregroundColor: fg, padding: EdgeInsets.zero),
                        child: Text(actionLabel!, style: text.labelLarge!.copyWith(color: fg, decoration: TextDecoration.underline, decorationColor: fg)),
                      ),
                    ),
                ],
              ),
            ),
          ),
          if (onDismiss != null) IconButton(onPressed: onDismiss, tooltip: dismissLabel, color: fg, icon: const Icon(Icons.close)),
        ],
      ),
    );
  }
}
