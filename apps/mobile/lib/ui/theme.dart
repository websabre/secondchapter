import 'package:material_ui/material_ui.dart';

import 'tokens.dart';

/// The app's Material 3 theme, built only from tokens.dart. Every text style in it is at least
/// [AppType.small] (16sp), so even Material's own small text (helper, counter, tooltip) stays readable.
abstract final class AppTheme {
  static TextStyle _style(double size, {FontWeight weight = AppType.regular, Color color = AppColors.ink, double height = AppType.lineHeight}) =>
      TextStyle(
        fontFamily: AppType.family,
        fontFamilyFallback: AppType.fallback,
        fontSize: size,
        fontWeight: weight,
        color: color,
        height: height,
      );

  static final TextTheme textTheme = TextTheme(
    displayLarge: _style(AppType.headline, weight: AppType.strong, height: AppType.headingLineHeight),
    displayMedium: _style(AppType.headline, weight: AppType.strong, height: AppType.headingLineHeight),
    displaySmall: _style(AppType.headline, weight: AppType.strong, height: AppType.headingLineHeight),
    headlineLarge: _style(AppType.headline, weight: AppType.strong, height: AppType.headingLineHeight),
    headlineMedium: _style(AppType.headline, weight: AppType.strong, height: AppType.headingLineHeight),
    headlineSmall: _style(AppType.headline, weight: AppType.strong, height: AppType.headingLineHeight),
    titleLarge: _style(AppType.title, weight: AppType.strong, height: AppType.headingLineHeight),
    titleMedium: _style(AppType.body, weight: AppType.strong),
    titleSmall: _style(AppType.small, weight: AppType.strong),
    bodyLarge: _style(AppType.body),
    bodyMedium: _style(AppType.body),
    bodySmall: _style(AppType.small, color: AppColors.inkMuted),
    labelLarge: _style(AppType.body, weight: AppType.strong, height: AppType.headingLineHeight),
    labelMedium: _style(AppType.small, weight: AppType.strong, height: AppType.headingLineHeight),
    labelSmall: _style(AppType.small, weight: AppType.strong, height: AppType.headingLineHeight),
  );

  static const ColorScheme colorScheme = ColorScheme.light(
    primary: AppColors.primary,
    onPrimary: AppColors.onPrimary,
    primaryContainer: AppColors.primaryContainer,
    onPrimaryContainer: AppColors.onPrimaryContainer,
    secondary: AppColors.accent,
    onSecondary: AppColors.onPrimary,
    secondaryContainer: AppColors.accentContainer,
    onSecondaryContainer: AppColors.onAccentContainer,
    tertiary: AppColors.success,
    tertiaryContainer: AppColors.successContainer,
    onTertiaryContainer: AppColors.onSuccessContainer,
    error: AppColors.error,
    onError: AppColors.onPrimary,
    errorContainer: AppColors.errorContainer,
    onErrorContainer: AppColors.onErrorContainer,
    surface: AppColors.surface,
    onSurface: AppColors.ink,
    onSurfaceVariant: AppColors.inkMuted,
    surfaceContainerLowest: AppColors.surface,
    surfaceContainerLow: AppColors.bg,
    surfaceContainer: AppColors.bg,
    surfaceContainerHigh: AppColors.muted,
    surfaceContainerHighest: AppColors.muted,
    surfaceTint: Colors.transparent,
    outline: AppColors.outline,
    outlineVariant: AppColors.divider,
    scrim: AppColors.scrim,
  );

  static ThemeData light() {
    final text = textTheme;
    const stadium = StadiumBorder();
    final inputBorder = OutlineInputBorder(
      borderRadius: BorderRadius.circular(AppRadius.input),
      borderSide: const BorderSide(color: AppColors.outline, width: AppSize.outlineWidth),
    );
    // Height only: PrimaryButton and SecondaryButton stretch themselves, so a theme default never forces infinite width in a Row.
    const buttonMin = Size(AppSize.tapTarget, AppSize.button);
    const buttonPadding = EdgeInsets.symmetric(horizontal: AppSpace.xl, vertical: AppSpace.m);

    return ThemeData(
      useMaterial3: true,
      colorScheme: colorScheme,
      fontFamily: AppType.family,
      fontFamilyFallback: AppType.fallback,
      scaffoldBackgroundColor: AppColors.bg,
      canvasColor: AppColors.bg,
      textTheme: text,
      primaryTextTheme: text.apply(bodyColor: AppColors.onPrimary, displayColor: AppColors.onPrimary),
      materialTapTargetSize: MaterialTapTargetSize.padded,
      visualDensity: VisualDensity.standard,
      splashFactory: InkRipple.splashFactory,
      iconTheme: const IconThemeData(color: AppColors.ink, size: AppSize.icon),
      dividerTheme: const DividerThemeData(color: AppColors.divider, thickness: AppSize.hairline, space: AppSpace.xxl),
      appBarTheme: AppBarTheme(
        backgroundColor: AppColors.bg,
        foregroundColor: AppColors.ink,
        elevation: AppElevation.none,
        scrolledUnderElevation: AppElevation.none,
        centerTitle: false,
        titleTextStyle: text.titleLarge,
        toolbarHeight: AppSize.button + AppSpace.s,
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          minimumSize: buttonMin,
          padding: buttonPadding,
          shape: stadium,
          backgroundColor: AppColors.primary,
          foregroundColor: AppColors.onPrimary,
          disabledBackgroundColor: AppColors.muted,
          disabledForegroundColor: AppColors.inkMuted,
          textStyle: text.labelLarge,
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          minimumSize: buttonMin,
          padding: buttonPadding,
          shape: stadium,
          foregroundColor: AppColors.primary,
          disabledForegroundColor: AppColors.inkMuted,
          side: const BorderSide(color: AppColors.outline, width: AppSize.outlineWidth),
          textStyle: text.labelLarge,
        ),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(
          minimumSize: const Size(AppSize.tapTarget, AppSize.tapTarget),
          padding: const EdgeInsets.symmetric(horizontal: AppSpace.m, vertical: AppSpace.s),
          foregroundColor: AppColors.primary,
          disabledForegroundColor: AppColors.inkMuted,
          textStyle: text.labelLarge,
          shape: stadium,
        ),
      ),
      iconButtonTheme: IconButtonThemeData(
        style: IconButton.styleFrom(
          minimumSize: const Size(AppSize.tapTarget, AppSize.tapTarget),
          foregroundColor: AppColors.ink,
        ),
      ),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: AppColors.surface,
        contentPadding: const EdgeInsets.symmetric(horizontal: AppSpace.l, vertical: AppSpace.l),
        hintStyle: text.bodyLarge!.copyWith(color: AppColors.inkMuted),
        helperStyle: text.bodySmall,
        errorStyle: text.bodySmall!.copyWith(color: AppColors.error),
        helperMaxLines: 4,
        errorMaxLines: 4,
        border: inputBorder,
        enabledBorder: inputBorder,
        focusedBorder: inputBorder.copyWith(borderSide: const BorderSide(color: AppColors.primary, width: AppSize.focusWidth)),
        errorBorder: inputBorder.copyWith(borderSide: const BorderSide(color: AppColors.error, width: AppSize.outlineWidth)),
        focusedErrorBorder: inputBorder.copyWith(borderSide: const BorderSide(color: AppColors.error, width: AppSize.focusWidth)),
      ),
      cardTheme: CardThemeData(
        color: AppColors.surface,
        elevation: AppElevation.none,
        margin: EdgeInsets.zero,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(AppRadius.card),
          side: const BorderSide(color: AppColors.divider),
        ),
      ),
      chipTheme: ChipThemeData(
        backgroundColor: AppColors.muted,
        selectedColor: AppColors.primaryContainer,
        labelStyle: text.labelMedium,
        side: BorderSide.none,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(AppRadius.chip)),
        padding: const EdgeInsets.symmetric(horizontal: AppSpace.s, vertical: AppSpace.xs),
      ),
      listTileTheme: ListTileThemeData(
        minVerticalPadding: AppSpace.m,
        contentPadding: const EdgeInsets.symmetric(horizontal: AppSpace.screen),
        titleTextStyle: text.bodyLarge,
        subtitleTextStyle: text.bodySmall,
        iconColor: AppColors.ink,
      ),
      navigationBarTheme: NavigationBarThemeData(
        backgroundColor: AppColors.surface,
        indicatorColor: AppColors.primaryContainer,
        elevation: AppElevation.none,
        height: AppSize.bottomBar,
        labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
        labelTextStyle: WidgetStatePropertyAll(text.labelMedium!.copyWith(color: AppColors.ink)),
        iconTheme: WidgetStateProperty.resolveWith((s) => IconThemeData(
              color: s.contains(WidgetState.selected) ? AppColors.onPrimaryContainer : AppColors.inkMuted,
              size: AppSize.icon,
            )),
      ),
      bottomSheetTheme: const BottomSheetThemeData(
        backgroundColor: AppColors.surface,
        modalBackgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        elevation: AppElevation.sheet,
        modalElevation: AppElevation.sheet,
        showDragHandle: true,
        dragHandleColor: AppColors.outline,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(AppRadius.sheet))),
      ),
      dialogTheme: DialogThemeData(
        backgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        elevation: AppElevation.sheet,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(AppRadius.card)),
        titleTextStyle: text.titleLarge,
        contentTextStyle: text.bodyLarge,
      ),
      snackBarTheme: SnackBarThemeData(
        backgroundColor: AppColors.ink,
        contentTextStyle: text.bodyLarge!.copyWith(color: AppColors.onPrimary),
        actionTextColor: AppColors.primaryContainer,
        behavior: SnackBarBehavior.floating,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(AppRadius.input)),
      ),
      switchTheme: SwitchThemeData(
        thumbColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? AppColors.onPrimary : AppColors.outline),
        trackColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? AppColors.primary : AppColors.muted),
        trackOutlineColor: const WidgetStatePropertyAll(AppColors.outline),
      ),
      checkboxTheme: CheckboxThemeData(
        fillColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? AppColors.primary : AppColors.surface),
        side: const BorderSide(color: AppColors.outline, width: AppSize.focusWidth),
      ),
      radioTheme: RadioThemeData(
        fillColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? AppColors.primary : AppColors.outline),
      ),
      progressIndicatorTheme: const ProgressIndicatorThemeData(
        color: AppColors.primary,
        linearTrackColor: AppColors.muted,
        circularTrackColor: Colors.transparent,
      ),
      tooltipTheme: TooltipThemeData(textStyle: text.bodySmall!.copyWith(color: AppColors.onPrimary)),
    );
  }
}
