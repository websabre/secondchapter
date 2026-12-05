import 'dart:async';

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';

/// First run (screens A1 and A2, docs/ui/screens/A-first-run.md): choose a language, then Welcome in that
/// language. The choice applies at once; "Get started" moves on to the phone number.
class LanguageScreen extends StatefulWidget {
  const LanguageScreen({super.key});

  @override
  State<LanguageScreen> createState() => _LanguageScreenState();
}

class _LanguageScreenState extends State<LanguageScreen> {
  bool _welcome = false;

  Future<void> _choose(String code) async {
    await AppScope.read(context).switchLanguage(code);
    if (mounted) setState(() => _welcome = true);
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    if (!_welcome) {
      // Nobody has chosen yet, so ask in both languages.
      final en = lookupAppLocalizations(const Locale('en'));
      final te = lookupAppLocalizations(const Locale('te'));
      return StepPage(
        title: en.chooseLanguageTitle,
        subtitle: te.chooseLanguageTitle,
        children: [LanguageSwitch(current: null, keyPrefix: 'lang-', onChanged: _choose)],
      );
    }
    return StepPage(
      title: l10n.helloTitle,
      body: l10n.helloBody,
      onBack: () => setState(() => _welcome = false),
      topActions: const [LanguageButton()],
      primary: PrimaryButton(
        key: const Key('welcome-start'),
        label: l10n.welcomeStart,
        onPressed: () => state.chooseLanguage(state.languageCode),
      ),
      children: [
        IconLine(icon: Icons.verified_outlined, text: l10n.welcomePointVerified),
        IconLine(icon: Icons.visibility_outlined, text: l10n.welcomePointControl),
        IconLine(icon: Icons.chat_bubble_outline, text: l10n.welcomePointFreeChat),
        IconLine(icon: Icons.delete_outline, text: l10n.welcomePointDelete),
      ],
    );
  }
}

/// FR-01 (screens A3 and A4): phone, then code. WhatsApp first; after the resend timer, or when sending fails,
/// the member can ask again or switch to SMS. The code signs in by itself at the sixth digit (autofill).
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
      final sent = await AppScope.read(context).requestOtp(_phone.text, channel: channel);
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
    if (_busy) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppScope.read(context).verifyOtp(_phone.text, _code.text);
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

  void _changeNumber() => setState(() {
        _sent = null;
        _error = null;
      });

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final error = _error == null ? null : errorMessage(l10n, _error!);
    final smsButton = SecondaryButton(
      key: const Key('use-sms'),
      label: l10n.sendBySmsButton,
      icon: Icons.sms_outlined,
      onPressed: _busy ? null : () => _send(channel: 'sms'),
    );

    if (_sent == null) {
      // Only a bad number marks the field; sending problems (not sent, wait, offline) are not the member's input.
      final fieldError = _error is ApiException && (_error as ApiException).code == 'invalid_phone' ? error : null;
      final sendError = fieldError == null ? error : null;
      return StepPage(
        title: l10n.phoneTitle,
        body: l10n.phoneBody,
        topActions: const [LanguageButton()],
        primary: PrimaryButton(key: const Key('send-code'), label: l10n.sendCodeButton, busy: _busy, onPressed: _send),
        secondary: _fallbackOffered == 'sms' && _error != null ? smsButton : null,
        children: [
          AutofillGroup(
            child: InputField(
              label: l10n.phoneLabel,
              helper: l10n.phoneHint,
              error: fieldError,
              fieldKey: const Key('phone'),
              controller: _phone,
              prefixText: '+91 ',
              keyboardType: TextInputType.phone,
              autofillHints: const [AutofillHints.telephoneNumberNational],
              inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9 +\-]')), LengthLimitingTextInputFormatter(16)],
              textInputAction: TextInputAction.done,
              onSubmitted: (_) => _send(),
            ),
          ),
          if (sendError != null) ...[
            const SizedBox(height: AppSpace.l),
            Semantics(liveRegion: true, child: AppBanner(key: const Key('error'), kind: BannerKind.error, message: sendError)),
          ],
        ],
      );
    }

    final failedCode = _error is ApiException && (_error as ApiException).code.startsWith('code_');
    final canResend = _secondsLeft <= 0 || failedCode;
    final text = Theme.of(context).textTheme;
    return StepPage(
      title: l10n.otpTitle,
      body: _sent!.channel == 'sms' ? l10n.otpSentSms(_sent!.maskedPhone) : l10n.otpSentWhatsApp(_sent!.maskedPhone),
      onBack: _changeNumber,
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('verify'), label: l10n.verifyButton, busy: _busy, onPressed: _verify),
      children: [
        AutofillGroup(
          child: OtpField(
            label: l10n.otpLabel,
            controller: _code,
            fieldKey: const Key('code'),
            error: error,
            onCompleted: (_) => _verify(), // autofill or the last digit typed: sign in straight away
          ),
        ),
        const SizedBox(height: AppSpace.xl),
        if (!canResend)
          Row(
            children: [
              const ExcludeSemantics(child: ScaledIcon(Icons.schedule, color: AppColors.inkMuted)),
              const SizedBox(width: AppSpace.s),
              Expanded(child: Text(l10n.resendIn(_secondsLeft), key: const Key('resend-timer'), style: text.bodyLarge)),
            ],
          )
        else ...[
          SecondaryButton(
            key: const Key('resend'),
            label: l10n.resendButton,
            icon: Icons.refresh,
            onPressed: _busy ? null : () => _send(channel: _sent!.channel),
          ),
          if (_fallbackOffered == 'sms' && _sent!.channel != 'sms') ...[const SizedBox(height: AppSpace.m), smsButton],
        ],
        const SizedBox(height: AppSpace.m),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextAction(key: const Key('change-number'), label: l10n.changeNumberButton, icon: Icons.edit_outlined, onPressed: _changeNumber),
        ),
      ],
    );
  }
}

/// Screen A10: offered once, after the first code sign-in on this phone reaches Home.
class BiometricOfferScreen extends StatefulWidget {
  const BiometricOfferScreen({super.key});

  @override
  State<BiometricOfferScreen> createState() => _BiometricOfferScreenState();
}

class _BiometricOfferScreenState extends State<BiometricOfferScreen> {
  bool _busy = false;

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    return StepPage(
      title: l10n.biometricOfferTitle,
      body: l10n.biometricOfferBody,
      topActions: const [LanguageButton()],
      primary: PrimaryButton(
        key: const Key('biometric-yes'),
        label: l10n.biometricOfferYes,
        icon: Icons.fingerprint,
        busy: _busy,
        onPressed: () async {
          setState(() => _busy = true);
          await state.acceptBiometricOffer(l10n.biometricReason);
        },
      ),
      secondary: SecondaryButton(key: const Key('biometric-later'), label: l10n.biometricOfferLater, onPressed: _busy ? null : state.declineBiometricOffer),
      children: const [_LockPicture()],
    );
  }
}

/// Screen A11: shown on app open when the fingerprint or screen-lock unlock is on.
class UnlockScreen extends StatelessWidget {
  const UnlockScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    return StepPage(
      title: l10n.unlockTitle,
      body: l10n.unlockBody,
      topActions: const [LanguageButton()],
      primary: PrimaryButton(
        key: const Key('unlock-button'),
        label: l10n.unlockButton,
        icon: Icons.fingerprint,
        onPressed: () => state.unlock(l10n.biometricReason),
      ),
      secondary: TextAction(key: const Key('sign-in-again'), label: l10n.signInAgainButton, onPressed: state.signInAgain),
      children: const [_LockPicture()],
    );
  }
}

class _LockPicture extends StatelessWidget {
  const _LockPicture();

  @override
  Widget build(BuildContext context) => const ExcludeSemantics(
        child: Center(
          child: CircleAvatar(
            radius: AppSize.iconLarge,
            backgroundColor: AppColors.primaryContainer,
            child: Icon(Icons.fingerprint, size: AppSize.iconLarge, color: AppColors.onPrimaryContainer),
          ),
        ),
      );
}
