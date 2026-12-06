import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../tokens.dart';
import 'buttons.dart';
import 'scaled_icon.dart';

enum Delivery { sending, sent, seen, failed }

/// One chat message. Mine sit on the right in light teal, theirs on the left in white. Under my messages:
/// the time and Sent or Seen. A failed message says "Not sent. Tap to try again" and the whole line is the
/// retry button (checkpoint 1 decision 4); the screen keeps the typed text.
class ChatBubble extends StatelessWidget {
  const ChatBubble({super.key, required this.text, required this.mine, required this.time, this.delivery = Delivery.sent, this.onRetry});

  final String text;
  final bool mine;

  /// Already formatted for the member's language, e.g. "10:42 am".
  final String time;
  final Delivery delivery;
  final VoidCallback? onRetry;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context).textTheme;
    final failed = mine && delivery == Delivery.failed;
    final radius = Radius.circular(AppRadius.bubble);
    const corner = Radius.circular(AppSpace.xs);
    final bubble = Container(
      padding: const EdgeInsets.symmetric(horizontal: AppSpace.l, vertical: AppSpace.m),
      decoration: BoxDecoration(
        color: mine ? AppColors.primaryContainer : AppColors.surface,
        border: mine ? (failed ? Border.all(color: AppColors.error, width: AppSize.outlineWidth) : null) : Border.all(color: AppColors.divider),
        borderRadius: BorderRadius.only(
          topLeft: radius,
          topRight: radius,
          bottomLeft: mine ? radius : corner,
          bottomRight: mine ? corner : radius,
        ),
      ),
      child: Text(text, style: theme.bodyLarge!.copyWith(color: mine ? AppColors.onPrimaryContainer : AppColors.ink)),
    );

    final (IconData? icon, String? status) = !mine
        ? (null, null)
        : switch (delivery) {
            Delivery.sending => (Icons.schedule, l10n.msgSending),
            Delivery.sent => (Icons.done, l10n.msgSent),
            Delivery.seen => (Icons.done_all, l10n.msgSeen),
            Delivery.failed => (Icons.error_outline, l10n.msgNotSent),
          };
    final meta = failed
        ? Semantics(
            button: true,
            child: InkWell(
              key: const Key('retry-message'),
              onTap: onRetry,
              borderRadius: BorderRadius.circular(AppSpace.s),
              child: ConstrainedBox(
                constraints: const BoxConstraints(minHeight: AppSize.tapTarget),
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Padding(padding: EdgeInsets.only(top: 2), child: ScaledIcon(Icons.refresh, color: AppColors.error)),
                    const SizedBox(width: AppSpace.xs),
                    Flexible(child: Text(status!, style: theme.bodySmall!.copyWith(color: AppColors.error))),
                  ],
                ),
              ),
            ),
          )
        // Wrap, not Row: at 200% text the status moves under the time instead of breaking mid-word.
        : Wrap(
            alignment: WrapAlignment.end,
            crossAxisAlignment: WrapCrossAlignment.center,
            spacing: AppSpace.s,
            children: [
              Text(time, style: theme.bodySmall),
              if (icon != null)
                Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    ExcludeSemantics(child: ScaledIcon(icon, size: AppSize.icon * 0.75, color: AppColors.inkMuted)),
                    const SizedBox(width: AppSpace.xs),
                    Text(status!, style: theme.bodySmall),
                  ],
                ),
            ],
          );

    return Align(
      alignment: mine ? AlignmentDirectional.centerEnd : AlignmentDirectional.centerStart,
      child: FractionallySizedBox(
        widthFactor: 0.85,
        alignment: mine ? AlignmentDirectional.centerEnd : AlignmentDirectional.centerStart,
        child: Column(
          crossAxisAlignment: mine ? CrossAxisAlignment.end : CrossAxisAlignment.start,
          children: [
            bubble,
            Padding(padding: const EdgeInsets.only(top: AppSpace.xs), child: meta),
          ],
        ),
      ),
    );
  }
}

/// One conversation in the Chats list: the first letter of the name in a circle (no photo, so the list needs no
/// secure flag), the name and the newest message's time, a one-line preview, an optional note in marigold (such as
/// "Asks to share more") and the unread count. Read as one item, with the count in words ([unreadLabel]).
class ChatRow extends StatelessWidget {
  const ChatRow({
    super.key,
    required this.name,
    required this.preview,
    required this.onTap,
    this.time,
    this.note,
    this.unread = 0,
    this.unreadLabel,
  });

  final String name;
  final String preview;
  final String? time;
  final String? note;
  final int unread;
  final String? unreadLabel;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpace.m),
      child: Semantics(
        button: true,
        label: [name, ?time, preview, ?note, if (unread > 0) unreadLabel ?? '$unread'].join(', '),
        excludeSemantics: true,
        onTap: onTap,
        child: Material(
          color: AppColors.surface,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(AppRadius.card),
            side: const BorderSide(color: AppColors.divider),
          ),
          clipBehavior: Clip.antiAlias,
          child: InkWell(
            onTap: onTap,
            child: Padding(
              padding: const EdgeInsets.all(AppSpace.l),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  InitialAvatar(name: name),
                  const SizedBox(width: AppSpace.l),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Wrap(
                          spacing: AppSpace.s,
                          crossAxisAlignment: WrapCrossAlignment.center,
                          children: [
                            Text(name, style: text.titleMedium),
                            if (time != null) Text(time!, style: text.bodyMedium!.copyWith(color: AppColors.inkMuted)),
                            if (unread > 0)
                              Container(
                                constraints: const BoxConstraints(minWidth: AppSize.icon),
                                padding: const EdgeInsets.symmetric(horizontal: AppSpace.s, vertical: 2),
                                decoration: BoxDecoration(color: AppColors.primary, borderRadius: BorderRadius.circular(AppRadius.chip)),
                                child: Text('$unread', textAlign: TextAlign.center, style: text.labelMedium!.copyWith(color: AppColors.onPrimary)),
                              ),
                          ],
                        ),
                        const SizedBox(height: AppSpace.xs),
                        Text(
                          preview,
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                          style: text.bodyLarge!.copyWith(
                            color: unread > 0 ? AppColors.ink : AppColors.inkMuted,
                            fontWeight: unread > 0 ? AppType.strong : null,
                          ),
                        ),
                        if (note != null) ...[
                          const SizedBox(height: AppSpace.xs),
                          Row(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const ScaledIcon(Icons.front_hand_outlined, color: AppColors.accent, size: AppSize.icon * 0.8),
                              const SizedBox(width: AppSpace.xs),
                              Expanded(child: Text(note!, style: text.bodyMedium!.copyWith(color: AppColors.onAccentContainer))),
                            ],
                          ),
                        ],
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// The first letter of a name in a circle. Lists use it instead of a photo, so they need no secure flag.
/// Decorative: the name is always written next to it.
class InitialAvatar extends StatelessWidget {
  const InitialAvatar({super.key, required this.name});

  final String name;

  @override
  Widget build(BuildContext context) {
    final initial = name.isEmpty ? '?' : name.characters.first.toUpperCase();
    return ExcludeSemantics(
      child: Container(
        width: AppSize.iconLarge,
        height: AppSize.iconLarge,
        alignment: Alignment.center,
        decoration: const BoxDecoration(color: AppColors.primaryContainer, shape: BoxShape.circle),
        child: Text(initial,
            style: Theme.of(context).textTheme.titleLarge!.copyWith(color: AppColors.onPrimaryContainer), textScaler: TextScaler.noScaling),
      ),
    );
  }
}

/// The message box and a labelled Send button (slice G). Send is busy while sending; an empty box sends nothing.
/// At text scale 1.5 and above, Send moves under the box so the box keeps its width.
class ChatComposer extends StatelessWidget {
  const ChatComposer({
    super.key,
    required this.controller,
    required this.hint,
    required this.sendLabel,
    required this.onSend,
    this.busy = false,
    this.fieldKey,
    this.sendKey,
    this.maxLength = 2000,
  });

  final TextEditingController controller;
  final String hint;
  final String sendLabel;
  final VoidCallback onSend;
  final bool busy;
  final Key? fieldKey;
  final Key? sendKey;
  final int maxLength;

  @override
  Widget build(BuildContext context) {
    final stacked = MediaQuery.textScalerOf(context).scale(AppType.body) >= AppType.body * 1.5;
    final field = TextField(
      key: fieldKey,
      controller: controller,
      minLines: 1,
      maxLines: 4,
      maxLength: maxLength,
      textCapitalization: TextCapitalization.sentences,
      decoration: InputDecoration(hintText: hint, counterText: ''),
    );
    final send = PrimaryButton(key: sendKey, label: sendLabel, icon: Icons.send, busy: busy, expand: stacked, onPressed: onSend);
    return DecoratedBox(
      decoration: const BoxDecoration(
        color: AppColors.bg,
        border: Border(top: BorderSide(color: AppColors.divider)),
      ),
      child: Padding(
        padding: const EdgeInsets.fromLTRB(AppSpace.screen, AppSpace.m, AppSpace.screen, AppSpace.m),
        child: stacked
            ? Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [field, const SizedBox(height: AppSpace.s), send])
            : Row(crossAxisAlignment: CrossAxisAlignment.end, children: [Expanded(child: field), const SizedBox(width: AppSpace.s), send]),
      ),
    );
  }
}

/// A day line in a conversation ("Today", "Yesterday", "1 Dec"), read as a heading.
class DayDivider extends StatelessWidget {
  const DayDivider({super.key, required this.label});

  final String label;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.symmetric(vertical: AppSpace.m),
        child: Semantics(
          header: true,
          child: Center(
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: AppSpace.m, vertical: AppSpace.xs),
              decoration: BoxDecoration(color: AppColors.muted, borderRadius: BorderRadius.circular(AppRadius.chip)),
              child: Text(label, style: Theme.of(context).textTheme.bodyMedium!.copyWith(color: AppColors.inkMuted)),
            ),
          ),
        ),
      );
}
