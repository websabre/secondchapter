import 'package:material_ui/material_ui.dart';

/// Design tokens: token set A, "Teal and marigold" (docs/ui/tokens.md, chosen at checkpoint 2).
///
/// These are the only place a colour, size, radius, duration or font name is written. Screens and components
/// read them from here or from the theme (theme.dart), never as literals. Every text and background pair used
/// together is listed in [AppColors.textPairs] and checked for WCAG AA by test/ui/tokens_test.dart.
abstract final class AppColors {
  // Surfaces
  static const bg = Color(0xFFFAF7F2); // warm off-white screen background
  static const surface = Color(0xFFFFFFFF); // cards, sheets, inputs
  static const muted = Color(0xFFF2EDE5); // chips, skeletons, a locked photo

  // Text
  static const ink = Color(0xFF1E2421);
  static const inkMuted = Color(0xFF4D5652); // secondary text; still AA on every surface

  // Brand
  static const primary = Color(0xFF0E5E5A); // deep teal: buttons, links, the selected tab
  static const onPrimary = Color(0xFFFFFFFF);
  static const primaryContainer = Color(0xFFD7ECE8);
  static const onPrimaryContainer = Color(0xFF073F3B);

  /// Marigold. Used only for the verified badge, so the badge stands out.
  static const accent = Color(0xFF8F5400);
  static const accentContainer = Color(0xFFFBEBCB);
  static const onAccentContainer = Color(0xFF5C3600);

  // Lines
  static const outline = Color(0xFF7D857F); // input borders and secondary buttons: 3:1 against white
  static const divider = Color(0xFFE2DBD0); // decorative only

  // Status: always shown with an icon and words, never colour alone
  static const error = Color(0xFFB3261E);
  static const errorContainer = Color(0xFFFBE4E1);
  static const onErrorContainer = Color(0xFF7A1712);
  static const warningContainer = Color(0xFFFFF0D2);
  static const onWarningContainer = Color(0xFF6A4100);
  static const success = Color(0xFF2B6A2F);
  static const successContainer = Color(0xFFE2F0E0);
  static const onSuccessContainer = Color(0xFF1F4D22);

  /// Shadow under a bottom sheet only. Screens and cards are flat.
  static const scrim = Color(0x66000000);

  /// (name, text, background, minimum ratio). Body text needs 4.5:1; outlines and large icons need 3:1.
  static const textPairs = <(String, Color, Color, double)>[
    ('ink on bg', ink, bg, 4.5),
    ('ink on surface', ink, surface, 4.5),
    ('ink on muted', ink, muted, 4.5),
    ('inkMuted on bg', inkMuted, bg, 4.5),
    ('inkMuted on surface', inkMuted, surface, 4.5),
    ('inkMuted on muted', inkMuted, muted, 4.5),
    ('onPrimary on primary', onPrimary, primary, 4.5),
    ('primary on bg', primary, bg, 4.5),
    ('primary on surface', primary, surface, 4.5),
    ('onPrimaryContainer on primaryContainer', onPrimaryContainer, primaryContainer, 4.5),
    ('accent on surface', accent, surface, 4.5),
    ('onAccentContainer on accentContainer', onAccentContainer, accentContainer, 4.5),
    ('error on surface', error, surface, 4.5),
    ('error on bg', error, bg, 4.5),
    ('onErrorContainer on errorContainer', onErrorContainer, errorContainer, 4.5),
    ('onWarningContainer on warningContainer', onWarningContainer, warningContainer, 4.5),
    ('success on surface', success, surface, 4.5),
    ('onSuccessContainer on successContainer', onSuccessContainer, successContainer, 4.5),
    ('outline on surface', outline, surface, 3.0),
    ('outline on bg', outline, bg, 3.0),
  ];
}

/// Type. Noto Sans for Latin text, Noto Sans Telugu for Telugu script: Regular and SemiBold only, no italics.
/// Sizes are logical pixels and scale with the phone's text size; nothing clamps the member's choice.
abstract final class AppType {
  static const family = 'NotoSans';
  static const fallback = <String>['NotoSansTelugu'];

  static const headline = 28.0; // one per screen: the screen's question or title
  static const title = 22.0; // card and section titles
  static const body = 18.0; // everything people read
  static const small = 16.0; // the floor: helper text, captions, chips. Nothing smaller anywhere.

  /// Telugu stacks vowel signs above and below the line, so body text gets generous leading.
  static const lineHeight = 1.5;
  static const headingLineHeight = 1.3;

  static const regular = FontWeight.w400;
  static const strong = FontWeight.w600;
}

/// The 8dp grid. [xs] is only for the gap between an icon and its label.
abstract final class AppSpace {
  static const xs = 4.0;
  static const s = 8.0;
  static const m = 12.0;
  static const l = 16.0;
  static const screen = 20.0; // left and right padding of every screen
  static const xl = 24.0;
  static const xxl = 32.0;
}

abstract final class AppRadius {
  static const card = 20.0;
  static const chip = 20.0;
  static const input = 12.0;
  static const sheet = 28.0; // top corners of a bottom sheet
  static const bubble = 20.0;
  static const photo = 16.0;
  // Buttons are fully rounded (stadium); there is no number to tune.
}

abstract final class AppSize {
  static const tapTarget = 48.0; // the minimum for anything tappable
  static const button = 56.0; // primary and secondary buttons: full width, this tall
  static const icon = 24.0;
  static const iconLarge = 48.0; // empty and error states
  static const hairline = 1.0;
  static const outlineWidth = 1.5;
  static const focusWidth = 2.0;
  static const bottomBar = 80.0;
  static const otpCell = 56.0;
  static const progressBar = 8.0;
  static const spinner = 24.0;
}

/// Elevation: the app is flat. Only the bottom sheet lifts, so it reads as "on top".
abstract final class AppElevation {
  static const none = 0.0;
  static const sheet = 1.0;
}

/// Motion: short and subtle, and none at all when the phone asks to reduce motion.
abstract final class AppMotion {
  static const standard = Duration(milliseconds: 200);
  static const curve = Curves.easeOut;

  /// The duration to use here: zero when the member has turned animations off.
  static Duration of(BuildContext context) =>
      MediaQuery.maybeDisableAnimationsOf(context) ?? false ? Duration.zero : standard;
}
