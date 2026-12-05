import 'package:material_ui/material_ui.dart';

import '../tokens.dart';

/// An icon that sits next to words and grows with them when the member enlarges text (up to 2x), so at 200%
/// a badge's icon isn't a speck beside large text. Decorative icons (empty states, photo placeholders) keep
/// their fixed size and use Icon directly.
class ScaledIcon extends StatelessWidget {
  const ScaledIcon(this.icon, {super.key, this.size = AppSize.icon, this.color});

  final IconData icon;
  final double size;
  final Color? color;

  static double sizeFor(BuildContext context, double base) =>
      MediaQuery.textScalerOf(context).clamp(maxScaleFactor: 2).scale(base);

  @override
  Widget build(BuildContext context) => Icon(icon, size: sizeFor(context, size), color: color);
}
