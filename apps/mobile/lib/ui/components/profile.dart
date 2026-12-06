import 'dart:ui' show ImageFilter;

import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'scaled_icon.dart';
import 'badges.dart';

/// How much of a photo the viewer may see: the first two rungs of the Reveal Ladder.
enum PhotoReveal { hidden, blurred, clear }

/// A profile photo in its Reveal Ladder state. Hidden shows a lock and says when it will appear; blurred is
/// blurred here too, even though the server already sends a blurred copy, so a mistake upstream can't
/// show a clear face early. The caption sits under the photo, not on it, so it stays readable at any text size.
class PhotoTile extends StatelessWidget {
  const PhotoTile({super.key, required this.reveal, required this.name, this.image, this.aspectRatio = 4 / 5});

  final PhotoReveal reveal;
  final String name;
  final ImageProvider? image;
  final double aspectRatio;

  static const _blurSigma = 18.0;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final caption = switch (reveal) {
      PhotoReveal.hidden => (Icons.lock_outline, l10n.photoLocked),
      PhotoReveal.blurred => (Icons.blur_on, l10n.photoBlurred),
      PhotoReveal.clear => null,
    };
    Widget picture = image == null
        ? const _PhotoPlaceholder()
        : Image(image: image!, fit: BoxFit.cover, errorBuilder: (_, _, _) => const _PhotoPlaceholder()); // offline or gone: never an error box
    if (reveal == PhotoReveal.blurred) {
      picture = ImageFiltered(imageFilter: ImageFilter.blur(sigmaX: _blurSigma, sigmaY: _blurSigma), child: picture);
    }
    final box = ClipRRect(
      borderRadius: BorderRadius.circular(AppRadius.photo),
      child: AspectRatio(
        aspectRatio: aspectRatio,
        child: reveal == PhotoReveal.hidden
            ? const ColoredBox(
                color: AppColors.muted,
                child: Center(child: Icon(Icons.lock_outline, size: AppSize.iconLarge, color: AppColors.inkMuted)),
              )
            : picture,
      ),
    );
    return Semantics(
      image: true,
      label: caption?.$2 ?? l10n.photoOf(name),
      excludeSemantics: true,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        mainAxisSize: MainAxisSize.min,
        children: [
          box,
          if (caption != null) ...[
            const SizedBox(height: AppSpace.s),
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                ScaledIcon(caption.$1, color: AppColors.inkMuted),
                const SizedBox(width: AppSpace.s),
                Expanded(child: Text(caption.$2, style: text.bodySmall)),
              ],
            ),
          ],
        ],
      ),
    );
  }
}

/// Stands in for a photo that hasn't loaded (and in the gallery). Soft colours, no stock people.
class _PhotoPlaceholder extends StatelessWidget {
  const _PhotoPlaceholder();

  @override
  Widget build(BuildContext context) => const DecoratedBox(
        decoration: BoxDecoration(
          gradient: LinearGradient(
            begin: Alignment.topLeft,
            end: Alignment.bottomRight,
            colors: [AppColors.primaryContainer, AppColors.accentContainer],
          ),
        ),
        child: Center(child: Icon(Icons.person_outline, size: AppSize.iconLarge * 2, color: AppColors.onPrimaryContainer)),
      );
}

/// How far two people have climbed the Reveal Ladder: four segments, what is shared now, and what is next.
/// [current] is the highest rung both opened (0 to 4). Rung names come from the rungName_* copy.
class RungIndicator extends StatelessWidget {
  const RungIndicator({super.key, required this.current});

  final int current;

  static const rungs = 4;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final names = [l10n.rungName_1, l10n.rungName_2, l10n.rungName_3, l10n.rungName_4];
    final now = current <= 0 ? l10n.rungNothingShared : l10n.rungSharedSoFar(names[current.clamp(1, rungs) - 1]);
    final next = current < rungs ? l10n.rungNext(names[current.clamp(0, rungs - 1)]) : null;
    return MergeSemantics(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        mainAxisSize: MainAxisSize.min,
        children: [
          Row(
            children: [
              for (var i = 1; i <= rungs; i++) ...[
                if (i > 1) const SizedBox(width: AppSpace.xs),
                Expanded(
                  child: Container(
                    height: AppSize.progressBar,
                    decoration: BoxDecoration(
                      color: i <= current ? AppColors.primary : AppColors.muted,
                      borderRadius: BorderRadius.circular(AppSize.progressBar),
                      border: i <= current ? null : Border.all(color: AppColors.outline),
                    ),
                  ),
                ),
              ],
              const SizedBox(width: AppSpace.m),
              Text(l10n.rungCount(current.clamp(0, rungs)), style: text.labelMedium),
            ],
          ),
          const SizedBox(height: AppSpace.s),
          Text(now, style: text.bodyLarge),
          if (next != null) Text(next, style: text.bodySmall),
        ],
      ),
    );
  }
}

/// One person, as a vertical card (no swiping): photo in its reveal state, name and age, city, the verified
/// badge, when they were last active, how often they reply, their one line, and the card's actions.
class ProfileCard extends StatelessWidget {
  const ProfileCard({
    super.key,
    required this.name,
    required this.age,
    required this.city,
    required this.reveal,
    this.image,
    this.verified = true,
    required this.activeDaysAgo,
    this.replyRate,
    this.oneLine,
    this.onTap,
    this.actions = const [],
    this.showActivity = true,
    this.photoAspectRatio = 4 / 5,
  });

  final String name;
  final int age;
  final String city;
  final PhotoReveal reveal;
  final ImageProvider? image;
  final bool verified;
  final int activeDaysAgo;
  final int? replyRate;
  final String? oneLine;
  final VoidCallback? onTap;

  /// False hides last active and reply rate, e.g. on the member's own preview, where they aren't known.
  final bool showActivity;

  /// Usually a PrimaryButton and a SecondaryButton, stacked.
  final List<Widget> actions;

  /// 4:5 for a real photo. Suggestions are at step 0, where the photo is always hidden, so they use a short
  /// placeholder (16:9) and the person's name stays above the fold.
  final double photoAspectRatio;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final details = Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        PhotoTile(reveal: reveal, name: name, image: image, aspectRatio: photoAspectRatio),
        const SizedBox(height: AppSpace.l),
        Semantics(
          header: true,
          child: Text('$name, ${l10n.ageYears(age)}', style: text.titleLarge),
        ),
        const SizedBox(height: AppSpace.xs),
        Row(
          children: [
            const ExcludeSemantics(child: ScaledIcon(Icons.place_outlined, color: AppColors.inkMuted)),
            const SizedBox(width: AppSpace.xs),
            Expanded(child: Text(city, style: text.bodyLarge!.copyWith(color: AppColors.inkMuted))),
          ],
        ),
        const SizedBox(height: AppSpace.m),
        Wrap(
          spacing: AppSpace.s,
          runSpacing: AppSpace.s,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            if (verified) const VerifiedBadge(),
            if (showActivity) ...[
              ActiveBadge(daysAgo: activeDaysAgo),
              ReplyRateChip(percent: replyRate),
            ],
          ],
        ),
        if (oneLine != null && oneLine!.isNotEmpty) ...[
          const SizedBox(height: AppSpace.l),
          Text('“$oneLine”', style: text.bodyLarge),
        ],
      ],
    );
    return DecoratedBox(
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.card),
        border: Border.all(color: AppColors.divider),
      ),
      child: Padding(
        padding: const EdgeInsets.all(AppSpace.l),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (onTap == null)
              details
            else
              InkWell(borderRadius: BorderRadius.circular(AppRadius.photo), onTap: onTap, child: details),
            if (actions.isNotEmpty) const SizedBox(height: AppSpace.l),
            for (var i = 0; i < actions.length; i++) ...[
              if (i > 0) const SizedBox(height: AppSpace.m),
              actions[i],
            ],
          ],
        ),
      ),
    );
  }
}
