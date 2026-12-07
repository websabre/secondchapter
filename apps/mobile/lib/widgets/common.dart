import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import '../l10n/gen/app_localizations.dart';
import '../services/api_client.dart';
import '../ui/ui.dart';

/// One task per screen. Kept for the screens not yet redesigned; it is the design system's StepPage with the
/// language button, so they already share its layout.
class StepScaffold extends StatelessWidget {
  const StepScaffold({super.key, required this.title, this.body, required this.children, this.bottom, this.onBack,
      this.topActions = const [LanguageButton()], this.wrapActions = false});

  final String title;
  final String? body;
  final List<Widget> children;
  final Widget? bottom;
  final VoidCallback? onBack;

  /// The tabs put Updates before the language button.
  final List<Widget> topActions;
  final bool wrapActions;

  @override
  Widget build(BuildContext context) => StepPage(
        title: title,
        body: body,
        onBack: onBack,
        topActions: topActions,
        wrapActions: wrapActions,
        primary: bottom,
        children: children,
      );
}

/// Names the other language in that language; switching keeps everything typed on screen.
class LanguageButton extends StatelessWidget {
  const LanguageButton({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return LanguageSwitch(current: state.languageCode, compact: true, onChanged: state.switchLanguage);
  }
}

class BusyButton extends StatelessWidget {
  const BusyButton({super.key, required this.label, required this.onPressed, this.busy = false});

  final String label;
  final VoidCallback? onPressed;
  final bool busy;

  @override
  Widget build(BuildContext context) => FilledButton(
        onPressed: busy ? null : onPressed,
        child: busy
            ? const SizedBox.square(dimension: 24, child: CircularProgressIndicator(strokeWidth: 3))
            : Text(label),
      );
}

class ErrorText extends StatelessWidget {
  const ErrorText(this.message, {super.key});

  final String? message;

  @override
  Widget build(BuildContext context) => message == null
      ? const SizedBox.shrink()
      : Padding(
          padding: const EdgeInsets.only(top: 12),
          child: Semantics(
            liveRegion: true,
            child: Text(message!,
                key: const Key('error'),
                style: Theme.of(context).textTheme.bodyMedium?.copyWith(color: Theme.of(context).colorScheme.error)),
          ),
        );
}

/// Turns the server's stable error codes into plain words in the member's language.
String errorMessage(AppLocalizations l10n, Object error) {
  if (error is! ApiException) return l10n.errorGeneric;
  if (error.isNetwork) return l10n.errorNetwork;
  return switch (error.code) {
    'invalid_phone' => l10n.errorInvalidPhone,
    'code_invalid' => l10n.errorCodeInvalid(error.intField('attemptsLeft') ?? 0),
    'code_expired' => l10n.errorCodeExpired,
    'phone_locked' => l10n.errorPhoneLocked(((error.intField('retryAfterSeconds') ?? 900) / 60).ceil()),
    'rate_limited' => l10n.errorRateLimited(error.intField('retryAfterSeconds') ?? 30),
    'send_failed' => l10n.errorSendFailed,
    'channel_unavailable' => l10n.errorChannelUnavailable,
    'attestation_failed' => l10n.errorAttestation,
    'invalid_name' => l10n.errorInvalidName,
    'invalid_date_of_birth' => l10n.errorInvalidDob,
    'payment_failed' => l10n.errorPaymentFailed,
    'payment_unverified' => l10n.errorPaymentUnverified,
    'plans_unavailable' => l10n.errorPlansUnavailable,
    'terms_changed' => l10n.errorTermsChanged,
    'plus_free_now' => l10n.errorPlusFree,
    'purchase_other_account' => l10n.errorPurchaseOtherAccount,
    _ => l10n.errorGeneric,
  };
}
