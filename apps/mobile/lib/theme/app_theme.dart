import 'package:material_ui/material_ui.dart';

/// Theme for older and less tech-confident users: large text, strong contrast, big tap targets.
/// Text sizes are in logical pixels and scale with the system font size (tested at 200%);
/// never clamp the user's text scale.
class AppTheme {
  AppTheme._();

  static const Color _ink = Color(0xFF1B1B1F);
  static const Color _accent = Color(0xFF8A3B12); // 7.4:1 on white
  static const Color _paper = Color(0xFFFFFAF5);

  /// Minimum size for anything tappable (Material guidance is 48; we go larger).
  static const double minTapTarget = 56;

  static ThemeData light() {
    final scheme = ColorScheme.fromSeed(
      seedColor: _accent,
      primary: _accent,
      onPrimary: Colors.white,
      surface: _paper,
      onSurface: _ink,
    );

    const text = TextTheme(
      headlineMedium: TextStyle(fontSize: 30, fontWeight: FontWeight.w700, height: 1.25),
      titleLarge: TextStyle(fontSize: 24, fontWeight: FontWeight.w700, height: 1.3),
      bodyLarge: TextStyle(fontSize: 20, height: 1.5),
      bodyMedium: TextStyle(fontSize: 18, height: 1.5),
      labelLarge: TextStyle(fontSize: 20, fontWeight: FontWeight.w600),
    );

    final buttonStyle = ButtonStyle(
      minimumSize: const WidgetStatePropertyAll(Size(minTapTarget * 2, minTapTarget)),
      padding: const WidgetStatePropertyAll(EdgeInsets.symmetric(horizontal: 24, vertical: 14)),
      textStyle: WidgetStatePropertyAll(text.labelLarge),
    );

    return ThemeData(
      useMaterial3: true,
      colorScheme: scheme,
      scaffoldBackgroundColor: _paper,
      textTheme: text.apply(bodyColor: _ink, displayColor: _ink),
      materialTapTargetSize: MaterialTapTargetSize.padded,
      visualDensity: VisualDensity.standard,
      filledButtonTheme: FilledButtonThemeData(style: buttonStyle),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: buttonStyle.copyWith(
          side: const WidgetStatePropertyAll(BorderSide(color: _ink, width: 2)),
          foregroundColor: const WidgetStatePropertyAll(_ink),
        ),
      ),
    );
  }
}
