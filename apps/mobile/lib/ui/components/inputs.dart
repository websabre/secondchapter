import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../tokens.dart';
import 'scaled_icon.dart';

/// A text field with its label always visible above it (no floating label to chase), an optional helper line,
/// and an error that replaces the helper. The error is announced by the screen reader when it appears.
class InputField extends StatelessWidget {
  const InputField({
    super.key,
    required this.label,
    this.controller,
    this.helper,
    this.error,
    this.hint,
    this.keyboardType,
    this.inputFormatters,
    this.autofillHints,
    this.maxLines = 1,
    this.maxLength,
    this.onChanged,
    this.onSubmitted,
    this.textInputAction,
    this.enabled = true,
    this.fieldKey,
    this.prefixText,
    this.textCapitalization = TextCapitalization.none,
    this.showCounter = false,
  });

  final String label;
  final TextEditingController? controller;
  final String? helper;
  final String? error;
  final String? hint;
  final TextInputType? keyboardType;
  final List<TextInputFormatter>? inputFormatters;
  final Iterable<String>? autofillHints;
  final int? maxLines;
  final int? maxLength;
  final ValueChanged<String>? onChanged;
  final ValueChanged<String>? onSubmitted;
  final TextInputAction? textInputAction;
  final bool enabled;

  /// Key for the inner TextField, so tests and screens can enter text into it.
  final Key? fieldKey;

  /// Fixed text before the value, e.g. '+91 '.
  final String? prefixText;
  final TextCapitalization textCapitalization;

  /// Shows "12/140" under the field when [maxLength] is set.
  final bool showCounter;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final inputTheme = Theme.of(context).inputDecorationTheme;
    // MergeSemantics joins the visible label (and helper) with the field, so TalkBack reads
    // "Mobile number, edit box, 10 digits…" as one item.
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        MergeSemantics(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(label, style: text.titleMedium),
              const SizedBox(height: AppSpace.s),
              TextField(
                key: fieldKey,
                controller: controller,
                enabled: enabled,
                keyboardType: keyboardType,
                inputFormatters: inputFormatters,
                autofillHints: autofillHints,
                maxLines: maxLines,
                maxLength: maxLength,
                onChanged: onChanged,
                onSubmitted: onSubmitted,
                textInputAction: textInputAction,
                textCapitalization: textCapitalization,
                style: text.bodyLarge,
                decoration: InputDecoration(
                  hintText: hint,
                  // prefixIcon, not prefixText: Flutter hides prefixText until the field has focus, and the
                  // member should see "+91" before they start typing.
                  prefixIcon: prefixText == null
                      ? null
                      : Padding(
                          padding: const EdgeInsetsDirectional.only(start: AppSpace.l, end: AppSpace.xs),
                          child: Text(prefixText!, style: text.bodyLarge),
                        ),
                  prefixIconConstraints: const BoxConstraints(minWidth: 0, minHeight: 0),
                  helperText: error == null ? helper : null,
                  counterText: maxLength == null || showCounter ? null : '',
                  // Red outline when there is an error; the words (with an icon) come from FieldError below.
                  enabledBorder: error == null ? null : inputTheme.errorBorder,
                  focusedBorder: error == null ? null : inputTheme.focusedErrorBorder,
                ),
              ),
            ],
          ),
        ),
        if (error != null) FieldError(error!),
      ],
    );
  }
}

/// The error line under a field: icon plus words in the error colour, announced as it appears.
class FieldError extends StatelessWidget {
  const FieldError(this.message, {super.key});

  final String message;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(top: AppSpace.s),
        child: Semantics(
          liveRegion: true,
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Padding(
                padding: EdgeInsets.only(top: 2),
                child: ScaledIcon(Icons.error_outline, color: AppColors.error),
              ),
              const SizedBox(width: AppSpace.s),
              Expanded(
                child: Text(
                  message,
                  key: const Key('error'),
                  style: Theme.of(context).textTheme.bodySmall!.copyWith(color: AppColors.error),
                ),
              ),
            ],
          ),
        ),
      );
}

/// The 6-digit sign-in code. One field (not six), so Android's SMS and WhatsApp code autofill, paste and
/// TalkBack all work; drawn as six boxes so people can see how many digits are left.
/// Calls [onCompleted] when the last digit is typed.
class OtpField extends StatefulWidget {
  const OtpField({
    super.key,
    required this.label,
    required this.controller,
    this.length = 6,
    this.onCompleted,
    this.error,
    this.fieldKey,
  });

  final String label;
  final TextEditingController controller;
  final int length;
  final ValueChanged<String>? onCompleted;
  final String? error;
  final Key? fieldKey;

  @override
  State<OtpField> createState() => _OtpFieldState();
}

class _OtpFieldState extends State<OtpField> {
  final _focus = FocusNode();

  @override
  void initState() {
    super.initState();
    widget.controller.addListener(_changed);
    _focus.addListener(_changed);
  }

  @override
  void didUpdateWidget(OtpField old) {
    super.didUpdateWidget(old);
    if (old.controller != widget.controller) {
      old.controller.removeListener(_changed);
      widget.controller.addListener(_changed);
    }
  }

  @override
  void dispose() {
    widget.controller.removeListener(_changed);
    _focus.dispose();
    super.dispose();
  }

  void _changed() => setState(() {});

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final value = widget.controller.text;
    final hasError = widget.error != null;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        ExcludeSemantics(child: Text(widget.label, style: text.titleMedium)),
        const SizedBox(height: AppSpace.s),
        Stack(
          children: [
            // The boxes are a picture of the field; the real field below carries the semantics and input.
            ExcludeSemantics(
              child: LayoutBuilder(builder: (context, constraints) {
                  final gap = AppSpace.s;
                  final cell = ((constraints.maxWidth - gap * (widget.length - 1)) / widget.length).clamp(0.0, AppSize.otpCell);
                  return Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      for (var i = 0; i < widget.length; i++) ...[
                        if (i > 0) SizedBox(width: gap),
                        _cell(context, i < value.length ? value[i] : '', cell, i == value.length && _focus.hasFocus, hasError),
                      ],
                    ],
                  );
                }),
            ),
            Positioned.fill(
              child: Opacity(
                opacity: 0,
                alwaysIncludeSemantics: true,
                child: TextField(
                  key: widget.fieldKey,
                  controller: widget.controller,
                  focusNode: _focus,
                  keyboardType: TextInputType.number,
                  autofillHints: const [AutofillHints.oneTimeCode],
                  inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(widget.length)],
                  showCursor: false,
                  enableInteractiveSelection: false,
                  decoration: InputDecoration(labelText: widget.label, border: InputBorder.none, filled: false),
                  onChanged: (v) {
                    if (v.length == widget.length) widget.onCompleted?.call(v);
                  },
                ),
              ),
            ),
          ],
        ),
        if (widget.error != null) FieldError(widget.error!),
      ],
    );
  }

  Widget _cell(BuildContext context, String digit, double size, bool active, bool error) {
    final color = error ? AppColors.error : (active ? AppColors.primary : AppColors.outline);
    return Container(
      width: size,
      constraints: BoxConstraints(minHeight: AppSize.otpCell),
      alignment: Alignment.center,
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.input),
        border: Border.all(color: color, width: active || error ? AppSize.focusWidth : AppSize.outlineWidth),
      ),
      child: Text(digit, style: Theme.of(context).textTheme.headlineSmall),
    );
  }
}

/// A whole number chosen with minus and plus buttons, for example the "from" and "to" ages in the filters
/// (checkpoint 1 decision 10: steppers, not a slider). The buttons disable themselves at [min] and [max].
class NumberStepper extends StatelessWidget {
  const NumberStepper({
    super.key,
    required this.label,
    required this.value,
    required this.min,
    required this.max,
    required this.onChanged,
    required this.lessLabel,
    required this.moreLabel,
    this.step = 1,
  });

  final String label;
  final int value;
  final int min;
  final int max;
  final int step;
  final ValueChanged<int> onChanged;

  /// Screen reader names of the two buttons, e.g. "One less: Age from".
  final String lessLabel;
  final String moreLabel;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final canLess = value - step >= min;
    final canMore = value + step <= max;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(label, style: text.titleMedium),
        const SizedBox(height: AppSpace.s),
        Row(
          children: [
            _RoundButton(icon: Icons.remove, tooltip: lessLabel, onPressed: canLess ? () => onChanged(value - step) : null),
            Expanded(
              child: Semantics(
                liveRegion: true,
                label: label,
                value: '$value',
                excludeSemantics: true,
                child: Text('$value', textAlign: TextAlign.center, style: text.headlineSmall),
              ),
            ),
            _RoundButton(icon: Icons.add, tooltip: moreLabel, onPressed: canMore ? () => onChanged(value + step) : null),
          ],
        ),
      ],
    );
  }
}

class _RoundButton extends StatelessWidget {
  const _RoundButton({required this.icon, required this.tooltip, required this.onPressed});

  final IconData icon;
  final String tooltip;
  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) => IconButton.outlined(
        onPressed: onPressed,
        tooltip: tooltip,
        icon: Icon(icon),
        style: IconButton.styleFrom(
          minimumSize: const Size.square(AppSize.button),
          side: BorderSide(color: onPressed == null ? AppColors.divider : AppColors.outline, width: AppSize.outlineWidth),
          foregroundColor: AppColors.primary,
          disabledForegroundColor: AppColors.inkMuted,
        ),
      );
}
