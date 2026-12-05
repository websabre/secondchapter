import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';

/// Onboarding after sign-in has four steps: consent, then name, gender and date of birth.
const onboardingSteps = 4;

/// Screen A5: consent with purpose limits. The server's exact wording in the member's language, then one box
/// that is never ticked in advance; Continue stays off until the member ticks it.
class ConsentScreen extends StatefulWidget {
  const ConsentScreen({super.key});

  @override
  State<ConsentScreen> createState() => _ConsentScreenState();
}

class _ConsentScreenState extends State<ConsentScreen> {
  ConsentText? _consent;
  Object? _loadError;
  Object? _error;
  bool _ticked = false;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loadError = null);
    try {
      final c = await AppScope.read(context).consentText();
      if (mounted) setState(() => _consent = c);
    } on ApiException catch (e) {
      if (mounted) setState(() => _loadError = e);
    }
  }

  Future<void> _agree() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppScope.read(context).grantConsent(_consent!.version);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final consent = _consent;
    return StepPage(
      title: l10n.consentTitle,
      step: const (1, onboardingSteps),
      topActions: const [LanguageButton()],
      primary: consent == null
          ? null
          : PrimaryButton(key: const Key('agree'), label: l10n.continueButton, busy: _busy, onPressed: _ticked ? _agree : null),
      children: [
        if (_loadError != null)
          ErrorState(
            message: errorMessage(l10n, _loadError!),
            offline: _loadError is ApiException && (_loadError as ApiException).isNetwork,
            onRetry: _load,
          )
        else if (consent == null)
          const LoadingSkeleton(rows: 2)
        else ...[
          Container(
            padding: const EdgeInsets.all(AppSpace.l),
            decoration: BoxDecoration(
              color: AppColors.surface,
              borderRadius: BorderRadius.circular(AppRadius.input),
              border: Border.all(color: AppColors.divider),
            ),
            child: Text(consent.text[state.languageCode] ?? consent.text['en']!, key: const Key('consent-text'), style: text.bodyLarge),
          ),
          const SizedBox(height: AppSpace.m),
          Text(l10n.consentSeparateNote, style: text.bodySmall),
          const SizedBox(height: AppSpace.xl),
          CheckRow(
            key: const Key('consent-check'),
            label: l10n.consentCheck,
            value: _ticked,
            onChanged: (v) => setState(() => _ticked = v),
          ),
          if (_error != null) FieldError(errorMessage(l10n, _error!)),
        ],
      ],
    );
  }
}

/// FR-02, screens A6 to A8: name, gender and date of birth, one per screen, set only by the member and sent once
/// at Finish. Every step is saved in encrypted storage on the phone (AppState.drafts), so closing the app
/// and coming back resumes here. The widget keeps its own state, so switching language mid-way loses nothing.
class IdentityFlow extends StatefulWidget {
  const IdentityFlow({super.key});

  @override
  State<IdentityFlow> createState() => _IdentityFlowState();
}

class _IdentityFlowState extends State<IdentityFlow> {
  final _name = TextEditingController();
  final _day = TextEditingController();
  final _month = TextEditingController();
  final _year = TextEditingController();
  int _step = 0;
  String? _gender;
  String? _error;
  bool _busy = false;
  final _errorKey = GlobalKey();

  /// Shows an error and scrolls it into view: at large text sizes it can sit below the fold.
  void _showError(String message) {
    setState(() => _error = message);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final target = _errorKey.currentContext;
      if (target != null && target.mounted) Scrollable.ensureVisible(target, duration: AppMotion.of(target));
    });
  }

  @override
  void initState() {
    super.initState();
    _restore();
  }

  Future<void> _restore() async {
    final d = await AppScope.read(context).drafts.read();
    if (!mounted || d.isEmpty) return;
    setState(() {
      _name.text = d['name'] ?? '';
      _gender = d['gender'];
      _day.text = d['day'] ?? '';
      _month.text = d['month'] ?? '';
      _year.text = d['year'] ?? '';
      final step = int.tryParse(d['step'] ?? '') ?? 0;
      // Never resume past a step whose answer is missing.
      _step = step >= 1 && _name.text.trim().isEmpty ? 0 : (step >= 2 && _gender == null ? 1 : step.clamp(0, 2));
    });
  }

  Future<void> _save() => AppScope.read(context).drafts.write({
        'step': '$_step',
        'name': _name.text,
        'gender': ?_gender,
        'day': _day.text,
        'month': _month.text,
        'year': _year.text,
      });

  void _goTo(int step) {
    setState(() {
      _error = null;
      _step = step;
    });
    _save();
  }

  @override
  void dispose() {
    for (final c in [_name, _day, _month, _year]) {
      c.dispose();
    }
    super.dispose();
  }

  DateTime? _dob() {
    final d = int.tryParse(_day.text), m = int.tryParse(_month.text), y = int.tryParse(_year.text);
    if (d == null || m == null || y == null || y < 1900) return null;
    final date = DateTime(y, m, d);
    return date.year == y && date.month == m && date.day == d ? date : null; // rejects 31/02 etc.
  }

  Future<void> _finish() async {
    final l10n = AppLocalizations.of(context);
    await _save();
    final dob = _dob();
    if (dob == null) {
      _showError(l10n.errorInvalidDob);
      return;
    }
    if (!mounted) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppScope.read(context).setIdentity(_name.text.trim(), _gender!, dob);
    } on ApiException catch (e) {
      if (mounted && e.code != 'underage') _showError(errorMessage(l10n, e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);

    switch (_step) {
      case 0:
        return StepPage(
          title: l10n.nameTitle,
          body: l10n.nameBody,
          step: const (2, onboardingSteps),
          topActions: const [LanguageButton()],
          primary: PrimaryButton(
            key: const Key('name-next'),
            label: l10n.continueButton,
            onPressed: () => _name.text.trim().isEmpty ? setState(() => _error = l10n.errorInvalidName) : _goTo(1),
          ),
          children: [
            InputField(
              label: l10n.nameLabel,
              fieldKey: const Key('name'),
              controller: _name,
              error: _error,
              textCapitalization: TextCapitalization.words,
              autofillHints: const [AutofillHints.name],
              inputFormatters: [LengthLimitingTextInputFormatter(80)],
            ),
          ],
        );
      case 1:
        return StepPage(
          title: l10n.genderTitle,
          step: const (3, onboardingSteps),
          onBack: () => _goTo(0),
          topActions: const [LanguageButton()],
          children: [
            for (final (value, label) in [('woman', l10n.genderWoman), ('man', l10n.genderMan)]) ...[
              SecondaryButton(
                key: Key('gender-$value'),
                label: label,
                onPressed: () {
                  _gender = value;
                  _goTo(2);
                },
              ),
              const SizedBox(height: AppSpace.l),
            ],
          ],
        );
      default:
        // Side by side at normal text sizes; stacked when text is large, so labels like సంవత్సరం never break.
        final stacked = MediaQuery.textScalerOf(context).scale(AppType.body) > AppType.body * 1.5;
        Widget part(TextEditingController c, String label, int max, String key) => InputField(
              label: label,
              fieldKey: Key(key),
              controller: c,
              keyboardType: TextInputType.number,
              inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(max)],
            );
        final day = part(_day, l10n.dobDay, 2, 'dob-day');
        final month = part(_month, l10n.dobMonth, 2, 'dob-month');
        final year = part(_year, l10n.dobYear, 4, 'dob-year');
        final fields = stacked
            ? Column(children: [day, const SizedBox(height: AppSpace.l), month, const SizedBox(height: AppSpace.l), year])
            : Row(
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  Expanded(flex: 2, child: day),
                  const SizedBox(width: AppSpace.m),
                  Expanded(flex: 2, child: month),
                  const SizedBox(width: AppSpace.m),
                  Expanded(flex: 3, child: year),
                ],
              );
        return StepPage(
          title: l10n.dobTitle,
          body: l10n.dobBody,
          step: const (4, onboardingSteps),
          onBack: () => _goTo(1),
          topActions: const [LanguageButton()],
          primary: PrimaryButton(key: const Key('finish'), label: l10n.finishButton, busy: _busy, onPressed: _finish),
          children: [
            fields,
            const SizedBox(height: AppSpace.s),
            Text(l10n.dobExample, style: Theme.of(context).textTheme.bodySmall),
            if (_error != null) FieldError(_error!, key: _errorKey),
          ],
        );
    }
  }
}

/// Plain message screens: under-18 block, and the deletion confirmation.
class MessageScreen extends StatelessWidget {
  const MessageScreen({super.key, required this.title, required this.body, this.action, this.onAction});

  final String title;
  final String body;
  final String? action;
  final VoidCallback? onAction;

  @override
  Widget build(BuildContext context) => StepPage(
        title: title,
        body: body,
        topActions: const [LanguageButton()],
        primary: action == null ? null : PrimaryButton(key: const Key('message-action'), label: action!, onPressed: onAction),
      );
}
