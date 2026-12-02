import 'dart:async';

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../widgets/common.dart';

/// First run: pick a language. Two big buttons, each written in its own language.
class LanguageScreen extends StatelessWidget {
  const LanguageScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    return StepScaffold(
      title: l10n.chooseLanguageTitle,
      children: [
        FilledButton(key: const Key('lang-te'), onPressed: () => state.chooseLanguage('te'), child: Text(l10n.languageTelugu)),
        const SizedBox(height: 16),
        FilledButton(key: const Key('lang-en'), onPressed: () => state.chooseLanguage('en'), child: Text(l10n.languageEnglish)),
      ],
    );
  }
}

/// FR-01: phone, then code. WhatsApp first; after the resend timer, or when sending fails, the member
/// can ask again or switch to SMS. The code field supports Android autofill of one-time codes.
class SignInFlow extends StatefulWidget {
  const SignInFlow({super.key});

  @override
  State<SignInFlow> createState() => _SignInFlowState();
}

class _SignInFlowState extends State<SignInFlow> {
  final _phone = TextEditingController();
  final _code = TextEditingController();
  OtpSent? _sent;
  Object? _error;
  String? _fallbackOffered;
  bool _busy = false;
  int _secondsLeft = 0;
  Timer? _timer;

  @override
  void dispose() {
    _timer?.cancel();
    _phone.dispose();
    _code.dispose();
    super.dispose();
  }

  Future<void> _send({String channel = 'whatsapp'}) async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final sent = await AppScope.of(context).requestOtp(_phone.text, channel: channel);
      _code.clear();
      _startTimer(sent.resendAfterSeconds);
      setState(() {
        _sent = sent;
        _fallbackOffered = sent.fallbackChannel;
      });
    } on ApiException catch (e) {
      setState(() {
        _error = e;
        // Sending failed: offer the other channel straight away.
        _fallbackOffered = e.data['fallbackChannel'] as String? ?? _fallbackOffered;
      });
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _verify() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppScope.of(context).verifyOtp(_phone.text, _code.text);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  void _startTimer(int seconds) {
    _timer?.cancel();
    setState(() => _secondsLeft = seconds);
    if (seconds <= 0) return;
    _timer = Timer.periodic(const Duration(seconds: 1), (t) {
      if (!mounted) return t.cancel();
      setState(() => _secondsLeft--);
      if (_secondsLeft <= 0) t.cancel();
    });
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final error = _error == null ? null : errorMessage(l10n, _error!);

    if (_sent == null) {
      return StepScaffold(
        title: l10n.phoneTitle,
        body: l10n.phoneBody,
        bottom: BusyButton(key: const Key('send-code'), label: l10n.sendCodeButton, busy: _busy, onPressed: _send),
        children: [
          TextField(
            key: const Key('phone'),
            controller: _phone,
            keyboardType: TextInputType.phone,
            autofillHints: const [AutofillHints.telephoneNumberNational],
            inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9 +\-]')), LengthLimitingTextInputFormatter(16)],
            style: Theme.of(context).textTheme.titleLarge,
            decoration: InputDecoration(labelText: l10n.phoneLabel, helperText: l10n.phoneHint, prefixText: '+91 '),
            onSubmitted: (_) => _send(),
          ),
          ErrorText(error),
          if (_fallbackOffered == 'sms' && _error != null) ...[
            const SizedBox(height: 12),
            OutlinedButton(key: const Key('use-sms'), onPressed: _busy ? null : () => _send(channel: 'sms'), child: Text(l10n.sendBySmsButton)),
          ],
        ],
      );
    }

    final failedCode = _error is ApiException && (_error as ApiException).code.startsWith('code_');
    final canResend = _secondsLeft <= 0 || failedCode;
    return StepScaffold(
      title: l10n.otpTitle,
      body: _sent!.channel == 'sms' ? l10n.otpSentSms(_sent!.maskedPhone) : l10n.otpSentWhatsApp(_sent!.maskedPhone),
      onBack: () => setState(() {
        _sent = null;
        _error = null;
      }),
      bottom: BusyButton(key: const Key('verify'), label: l10n.verifyButton, busy: _busy, onPressed: _verify),
      children: [
        AutofillGroup(
          child: TextField(
            key: const Key('code'),
            controller: _code,
            keyboardType: TextInputType.number,
            autofillHints: const [AutofillHints.oneTimeCode],
            inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(6)],
            style: Theme.of(context).textTheme.headlineMedium?.copyWith(letterSpacing: 8),
            decoration: InputDecoration(labelText: l10n.otpLabel),
            onChanged: (v) {
              if (v.length == 6 && !_busy) _verify(); // autofill or last digit typed: sign in straight away
            },
          ),
        ),
        ErrorText(error),
        const SizedBox(height: 16),
        if (!canResend)
          Semantics(liveRegion: false, child: Text(l10n.resendIn(_secondsLeft), key: const Key('resend-timer')))
        else ...[
          OutlinedButton(
            key: const Key('resend'),
            onPressed: _busy ? null : () => _send(channel: _sent!.channel),
            child: Text(l10n.resendButton),
          ),
          if (_fallbackOffered == 'sms' && _sent!.channel != 'sms') ...[
            const SizedBox(height: 12),
            OutlinedButton(key: const Key('use-sms'), onPressed: _busy ? null : () => _send(channel: 'sms'), child: Text(l10n.sendBySmsButton)),
          ],
        ],
        const SizedBox(height: 12),
        TextButton(
          onPressed: () => setState(() {
            _sent = null;
            _error = null;
          }),
          child: Text(l10n.changeNumberButton),
        ),
      ],
    );
  }
}

/// Shown on app open when fingerprint/screen-lock unlock is on.
class UnlockScreen extends StatelessWidget {
  const UnlockScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    return StepScaffold(
      title: l10n.unlockTitle,
      bottom: FilledButton(key: const Key('unlock-button'), onPressed: () => state.unlock(l10n.biometricReason), child: Text(l10n.unlockButton)),
      children: [
        const Icon(Icons.fingerprint, size: 96, semanticLabel: ''),
        const SizedBox(height: 16),
        TextButton(key: const Key('sign-in-again'), onPressed: state.signInAgain, child: Text(l10n.signInAgainButton)),
      ],
    );
  }
}
