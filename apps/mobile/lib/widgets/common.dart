import 'package:material_ui/material_ui.dart';

import '../app_state.dart';
import '../l10n/gen/app_localizations.dart';
import '../services/api_client.dart';

/// One task per screen: a title, a short line of help, the content, and one main button at the bottom.
class StepScaffold extends StatelessWidget {
  const StepScaffold({super.key, required this.title, this.body, required this.children, this.bottom, this.onBack});

  final String title;
  final String? body;
  final List<Widget> children;
  final Widget? bottom;
  final VoidCallback? onBack;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Scaffold(
      appBar: AppBar(
        leading: onBack == null ? null : BackButton(onPressed: onBack),
        automaticallyImplyLeading: false,
        actions: const [LanguageButton()],
      ),
      body: SafeArea(
        child: Column(
          children: [
            Expanded(
              child: SingleChildScrollView(
                padding: const EdgeInsets.fromLTRB(24, 8, 24, 24),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Semantics(header: true, child: Text(title, style: theme.textTheme.headlineMedium)),
                    if (body != null) ...[
                      const SizedBox(height: 12),
                      Text(body!, style: theme.textTheme.bodyLarge),
                    ],
                    const SizedBox(height: 24),
                    ...children,
                  ],
                ),
              ),
            ),
            if (bottom != null) Padding(padding: const EdgeInsets.fromLTRB(24, 0, 24, 24), child: bottom),
          ],
        ),
      ),
    );
  }
}

/// Shows the other language's name in that language; switching keeps everything typed on screen.
class LanguageButton extends StatelessWidget {
  const LanguageButton({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    return Padding(
      padding: const EdgeInsets.only(right: 8),
      child: Semantics(
        button: true,
        label: l10n.switchLanguageHint,
        excludeSemantics: true,
        child: TextButton(
          key: const Key('switch-language'),
          onPressed: () => state.switchLanguage(state.languageCode == 'te' ? 'en' : 'te'),
          child: Text(l10n.switchLanguage, style: Theme.of(context).textTheme.labelLarge),
        ),
      ),
    );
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
    _ => l10n.errorGeneric,
  };
}
