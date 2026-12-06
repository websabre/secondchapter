import 'package:material_ui/material_ui.dart';

import '../tokens.dart';
import 'badges.dart';
import 'chat.dart';

/// Two to four labelled choices in one row, one selected (slice F: Received and Sent). Each is at least 48dp tall;
/// labels wrap at 200% text instead of being cut. Read as "Received, selected, button".
class SegmentTabs<T> extends StatelessWidget {
  const SegmentTabs({super.key, required this.segments, required this.selected, required this.onChanged});

  /// Each value with its label and the key tests find it by.
  final List<(T value, String label, Key? key)> segments;
  final T selected;
  final ValueChanged<T> onChanged;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Container(
      padding: const EdgeInsets.all(AppSpace.xs),
      decoration: BoxDecoration(color: AppColors.muted, borderRadius: BorderRadius.circular(AppRadius.chip)),
      child: Row(
        children: [
          for (final (value, label, key) in segments)
            Expanded(
              child: Semantics(
                button: true,
                selected: value == selected,
                inMutuallyExclusiveGroup: true,
                child: Material(
                  key: key,
                  color: value == selected ? AppColors.surface : AppColors.muted,
                  borderRadius: BorderRadius.circular(AppRadius.chip),
                  child: InkWell(
                    borderRadius: BorderRadius.circular(AppRadius.chip),
                    onTap: value == selected ? null : () => onChanged(value),
                    child: ConstrainedBox(
                      constraints: const BoxConstraints(minHeight: AppSize.tapTarget),
                      child: Center(
                        child: Padding(
                          padding: const EdgeInsets.symmetric(horizontal: AppSpace.s, vertical: AppSpace.xs),
                          child: Text(
                            label,
                            textAlign: TextAlign.center,
                            style: text.titleMedium!.copyWith(
                              color: value == selected ? AppColors.primary : AppColors.inkMuted,
                              fontWeight: value == selected ? AppType.strong : AppType.regular,
                            ),
                          ),
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ),
        ],
      ),
    );
  }
}

/// One like or number request (slice F): the first letter of the name, the name, what the request is in words,
/// its [StatusPill] and its history (one line each: sent, seen, answered, open until). Everything but the
/// [actions] reads as one item; the actions stay separate buttons.
class RequestCard extends StatelessWidget {
  const RequestCard({
    super.key,
    required this.name,
    required this.what,
    required this.status,
    required this.history,
    this.statusKey,
    this.actions = const [],
  });

  final String name;
  final String what;
  final RequestStatus status;
  final List<String> history;
  final Key? statusKey;
  final List<Widget> actions;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpace.m),
      child: DecoratedBox(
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
              // The pill and history use the full width under the name: long Telugu words have no space to wrap at.
              MergeSemantics(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        InitialAvatar(name: name),
                        const SizedBox(width: AppSpace.l),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(name, style: text.titleMedium),
                              const SizedBox(height: AppSpace.xs),
                              Text(what, style: text.bodyLarge),
                            ],
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: AppSpace.m),
                    KeyedSubtree(key: statusKey, child: StatusPill(status: status)),
                    const SizedBox(height: AppSpace.s),
                    for (final line in history) Text(line, style: text.bodyMedium!.copyWith(color: AppColors.inkMuted)),
                  ],
                ),
              ),
              if (actions.isNotEmpty) ...[
                const SizedBox(height: AppSpace.m),
                for (final (i, a) in actions.indexed) ...[
                  if (i > 0) const SizedBox(height: AppSpace.xs),
                  a,
                ],
              ],
            ],
          ),
        ),
      ),
    );
  }
}
