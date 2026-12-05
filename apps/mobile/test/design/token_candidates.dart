import 'package:material_ui/material_ui.dart';

/// Step 2 of the UI redesign: two candidate token sets. Only one survives into lib/ui/ after the owner picks.
/// Every text/background pair here was checked for WCAG AA (docs/ui/tokens.md).
class TokenCandidate {
  const TokenCandidate({
    required this.id,
    required this.name,
    required this.bg,
    required this.surface,
    required this.muted,
    required this.ink,
    required this.inkMuted,
    required this.primary,
    required this.primaryContainer,
    required this.onPrimaryContainer,
    required this.accent,
    required this.accentContainer,
    required this.onAccentContainer,
    required this.outline,
    required this.divider,
    required this.radiusCard,
    required this.radiusButton,
    required this.radiusChip,
    required this.headline,
    required this.title,
    required this.cardShadow,
  });

  final String id;
  final String name;
  final Color bg, surface, muted, ink, inkMuted;
  final Color primary, primaryContainer, onPrimaryContainer;
  final Color accent, accentContainer, onAccentContainer;
  final Color outline, divider;
  final double radiusCard, radiusButton, radiusChip;
  final double headline, title;

  /// A: flat cards with a hairline border. B: white cards lifted by a soft shadow.
  final bool cardShadow;

  static const body = 18.0;
  static const small = 16.0; // the floor: nothing smaller anywhere
  static const lineHeight = 1.5; // Telugu stacks need the room

  TextStyle get _base => TextStyle(fontFamily: 'NotoSans', fontFamilyFallback: const ['NotoSansTelugu'], color: ink, height: lineHeight);

  ThemeData theme() {
    final text = TextTheme(
      headlineSmall: _base.copyWith(fontSize: headline, fontWeight: FontWeight.w600, height: 1.3),
      titleLarge: _base.copyWith(fontSize: title, fontWeight: FontWeight.w600, height: 1.35),
      titleMedium: _base.copyWith(fontSize: body, fontWeight: FontWeight.w600),
      bodyLarge: _base.copyWith(fontSize: body),
      bodyMedium: _base.copyWith(fontSize: small, color: inkMuted),
      labelLarge: _base.copyWith(fontSize: body, fontWeight: FontWeight.w600, height: 1.3),
      labelMedium: _base.copyWith(fontSize: small, fontWeight: FontWeight.w600, height: 1.3),
    );
    final buttonShape = radiusButton >= 28
        ? const StadiumBorder()
        : RoundedRectangleBorder(borderRadius: BorderRadius.circular(radiusButton));
    return ThemeData(
      useMaterial3: true,
      fontFamily: 'NotoSans',
      fontFamilyFallback: const ['NotoSansTelugu'],
      scaffoldBackgroundColor: bg,
      colorScheme: ColorScheme.light(
        primary: primary,
        onPrimary: Colors.white,
        primaryContainer: primaryContainer,
        onPrimaryContainer: onPrimaryContainer,
        secondary: accent,
        secondaryContainer: accentContainer,
        onSecondaryContainer: onAccentContainer,
        surface: surface,
        onSurface: ink,
        onSurfaceVariant: inkMuted,
        surfaceContainerHighest: muted,
        outline: outline,
        outlineVariant: divider,
      ),
      textTheme: text,
      appBarTheme: AppBarTheme(backgroundColor: bg, foregroundColor: ink, elevation: 0, scrolledUnderElevation: 0, titleTextStyle: text.titleLarge),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(minimumSize: const Size.fromHeight(56), shape: buttonShape, textStyle: text.labelLarge),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          minimumSize: const Size.fromHeight(56),
          shape: buttonShape,
          foregroundColor: primary,
          side: BorderSide(color: outline, width: 1.5),
          textStyle: text.labelLarge,
        ),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(minimumSize: const Size(48, 48), foregroundColor: primary, textStyle: text.labelLarge),
      ),
      navigationBarTheme: NavigationBarThemeData(
        backgroundColor: surface,
        indicatorColor: primaryContainer,
        height: 80,
        labelTextStyle: WidgetStatePropertyAll(text.labelMedium!.copyWith(color: ink)),
        iconTheme: WidgetStateProperty.resolveWith((s) => IconThemeData(color: s.contains(WidgetState.selected) ? onPrimaryContainer : inkMuted, size: 26)),
      ),
      dividerTheme: DividerThemeData(color: divider, thickness: 1, space: 32),
    );
  }

  BoxDecoration card() => BoxDecoration(
        color: surface,
        borderRadius: BorderRadius.circular(radiusCard),
        border: cardShadow ? null : Border.all(color: divider),
        boxShadow: cardShadow ? const [BoxShadow(color: Color(0x1A000000), blurRadius: 12, offset: Offset(0, 3))] : null,
      );
}

const candidateA = TokenCandidate(
  id: 'a',
  name: 'A · Teal and marigold',
  bg: Color(0xFFFAF7F2),
  surface: Color(0xFFFFFFFF),
  muted: Color(0xFFF2EDE5),
  ink: Color(0xFF1E2421),
  inkMuted: Color(0xFF4D5652),
  primary: Color(0xFF0E5E5A),
  primaryContainer: Color(0xFFD7ECE8),
  onPrimaryContainer: Color(0xFF073F3B),
  accent: Color(0xFF8F5400),
  accentContainer: Color(0xFFFBEBCB),
  onAccentContainer: Color(0xFF5C3600),
  outline: Color(0xFF7D857F),
  divider: Color(0xFFE2DBD0),
  radiusCard: 20,
  radiusButton: 28,
  radiusChip: 20,
  headline: 28,
  title: 22,
  cardShadow: false,
);

const candidateB = TokenCandidate(
  id: 'b',
  name: 'B · Indigo and terracotta',
  bg: Color(0xFFF6F5F1),
  surface: Color(0xFFFFFFFF),
  muted: Color(0xFFECEAE4),
  ink: Color(0xFF1B1C23),
  inkMuted: Color(0xFF4A4C58),
  primary: Color(0xFF303F8F),
  primaryContainer: Color(0xFFDFE3F6),
  onPrimaryContainer: Color(0xFF1C2763),
  accent: Color(0xFF9C4A26),
  accentContainer: Color(0xFFF7E2D6),
  onAccentContainer: Color(0xFF6B2E12),
  outline: Color(0xFF767887),
  divider: Color(0xFFDEDCD5),
  radiusCard: 12,
  radiusButton: 12,
  radiusChip: 8,
  headline: 26,
  title: 20,
  cardShadow: true,
);
