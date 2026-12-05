import 'dart:math' as math;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/ui/ui.dart';

/// WCAG 2.x contrast ratio between two opaque colours.
double contrast(Color a, Color b) {
  double channel(double c) => c <= 0.04045 ? c / 12.92 : math.pow((c + 0.055) / 1.055, 2.4).toDouble();
  double luminance(Color c) => 0.2126 * channel(c.r) + 0.7152 * channel(c.g) + 0.0722 * channel(c.b);
  final (l1, l2) = (luminance(a), luminance(b));
  return (math.max(l1, l2) + 0.05) / (math.min(l1, l2) + 0.05);
}

void main() {
  group('colour tokens', () {
    for (final (name, fg, bg, min) in AppColors.textPairs) {
      test('$name meets ${min.toStringAsFixed(1)}:1', () {
        expect(contrast(fg, bg), greaterThanOrEqualTo(min), reason: '$name is ${contrast(fg, bg).toStringAsFixed(2)}:1');
      });
    }

    test('white on the error colour (destructive button) meets 4.5:1', () {
      expect(contrast(AppColors.onPrimary, AppColors.error), greaterThanOrEqualTo(4.5));
    });
  });

  group('theme', () {
    final theme = AppTheme.light();

    test('no text style is smaller than the 16sp floor', () {
      final t = theme.textTheme;
      final styles = {
        'displayLarge': t.displayLarge, 'displayMedium': t.displayMedium, 'displaySmall': t.displaySmall,
        'headlineLarge': t.headlineLarge, 'headlineMedium': t.headlineMedium, 'headlineSmall': t.headlineSmall,
        'titleLarge': t.titleLarge, 'titleMedium': t.titleMedium, 'titleSmall': t.titleSmall,
        'bodyLarge': t.bodyLarge, 'bodyMedium': t.bodyMedium, 'bodySmall': t.bodySmall,
        'labelLarge': t.labelLarge, 'labelMedium': t.labelMedium, 'labelSmall': t.labelSmall,
      };
      for (final MapEntry(:key, :value) in styles.entries) {
        expect(value?.fontSize, greaterThanOrEqualTo(AppType.small), reason: key);
      }
    });

    test('body text is 18sp with 1.5 line height, in Noto Sans with the Telugu fallback', () {
      expect(theme.textTheme.bodyLarge!.fontSize, AppType.body);
      expect(theme.textTheme.bodyLarge!.height, 1.5);
      expect(theme.textTheme.bodyLarge!.fontFamily, 'NotoSans');
      expect(theme.textTheme.bodyLarge!.fontFamilyFallback, ['NotoSansTelugu']);
    });

    test('only regular and semibold weights are used (the two bundled)', () {
      final t = theme.textTheme;
      for (final s in [t.headlineSmall, t.titleLarge, t.titleMedium, t.bodyLarge, t.bodySmall, t.labelLarge, t.labelMedium]) {
        expect([AppType.regular, AppType.strong], contains(s!.fontWeight));
      }
    });

    test('buttons are at least 56dp tall', () {
      expect(theme.filledButtonTheme.style!.minimumSize!.resolve({})!.height, AppSize.button);
      expect(theme.outlinedButtonTheme.style!.minimumSize!.resolve({})!.height, AppSize.button);
      expect(theme.textButtonTheme.style!.minimumSize!.resolve({})!.height, greaterThanOrEqualTo(AppSize.tapTarget));
    });

    test('colours come from the tokens', () {
      expect(theme.colorScheme.primary, AppColors.primary);
      expect(theme.scaffoldBackgroundColor, AppColors.bg);
      expect(theme.colorScheme.onSurface, AppColors.ink);
      expect(theme.colorScheme.error, AppColors.error);
    });
  });

  testWidgets('motion is off when the phone asks to reduce it', (tester) async {
    late Duration normal, reduced;
    await tester.pumpWidget(MediaQuery(
      data: const MediaQueryData(),
      child: Builder(builder: (c) => Builder(builder: (_) {
            normal = AppMotion.of(c);
            return const SizedBox();
          })),
    ));
    await tester.pumpWidget(MediaQuery(
      data: const MediaQueryData(disableAnimations: true),
      child: Builder(builder: (c) {
        reduced = AppMotion.of(c);
        return const SizedBox();
      }),
    ));
    expect(normal, AppMotion.standard);
    expect(reduced, Duration.zero);
  });
}
