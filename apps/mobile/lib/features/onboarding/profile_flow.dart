import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../widgets/common.dart';

/// Consent with purpose limits: the exact wording from the server, in the member's language.
class ConsentScreen extends StatefulWidget {
  const ConsentScreen({super.key});

  @override
  State<ConsentScreen> createState() => _ConsentScreenState();
}

class _ConsentScreenState extends State<ConsentScreen> {
  ConsentText? _consent;
  Object? _error;
  bool _busy = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_consent == null && _error == null) _load();
  }

  Future<void> _load() async {
    try {
      final c = await AppScope.of(context).consentText();
      if (mounted) setState(() => _consent = c);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  Future<void> _agree() async {
    setState(() => _busy = true);
    try {
      await AppScope.of(context).grantConsent(_consent!.version);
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
    return StepScaffold(
      title: l10n.consentTitle,
      bottom: BusyButton(key: const Key('agree'), label: l10n.consentAgree, busy: _busy || _consent == null, onPressed: _agree),
      children: [
        if (_consent == null && _error == null) Text(l10n.consentLoading),
        if (_consent != null)
          Text(_consent!.text[state.languageCode] ?? _consent!.text['en']!,
              key: const Key('consent-text'), style: Theme.of(context).textTheme.bodyLarge),
        ErrorText(_error == null ? null : errorMessage(l10n, _error!)),
      ],
    );
  }
}

/// FR-02: name, gender and date of birth, one per screen, set only by the member. Kept in this widget's
/// state, so switching language mid-way loses nothing.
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
    final dob = _dob();
    if (dob == null) {
      setState(() => _error = l10n.errorInvalidDob);
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppScope.of(context).setIdentity(_name.text.trim(), _gender!, dob);
    } on ApiException catch (e) {
      if (mounted && e.code != 'underage') setState(() => _error = errorMessage(l10n, e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final big = Theme.of(context).textTheme.titleLarge;

    switch (_step) {
      case 0:
        return StepScaffold(
          title: l10n.nameTitle,
          body: l10n.nameBody,
          bottom: FilledButton(
            key: const Key('name-next'),
            onPressed: () => _name.text.trim().isEmpty
                ? setState(() => _error = l10n.errorInvalidName)
                : setState(() {
                    _error = null;
                    _step = 1;
                  }),
            child: Text(l10n.continueButton),
          ),
          children: [
            TextField(
              key: const Key('name'),
              controller: _name,
              textCapitalization: TextCapitalization.words,
              autofillHints: const [AutofillHints.name],
              inputFormatters: [LengthLimitingTextInputFormatter(80)],
              style: big,
              decoration: InputDecoration(labelText: l10n.nameLabel),
            ),
            ErrorText(_error),
          ],
        );
      case 1:
        return StepScaffold(
          title: l10n.genderTitle,
          onBack: () => setState(() => _step = 0),
          children: [
            for (final (value, label) in [('woman', l10n.genderWoman), ('man', l10n.genderMan)]) ...[
              OutlinedButton(
                key: Key('gender-$value'),
                onPressed: () => setState(() {
                  _gender = value;
                  _step = 2;
                }),
                child: Text(label),
              ),
              const SizedBox(height: 16),
            ],
          ],
        );
      default:
        Widget part(TextEditingController c, String label, int max, String key) => Expanded(
              flex: max == 4 ? 2 : 1,
              child: TextField(
                key: Key(key),
                controller: c,
                keyboardType: TextInputType.number,
                inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(max)],
                style: big,
                decoration: InputDecoration(labelText: label),
              ),
            );
        return StepScaffold(
          title: l10n.dobTitle,
          body: l10n.dobBody,
          onBack: () => setState(() => _step = 1),
          bottom: BusyButton(key: const Key('finish'), label: l10n.finishButton, busy: _busy, onPressed: _finish),
          children: [
            Row(children: [
              part(_day, l10n.dobDay, 2, 'dob-day'),
              const SizedBox(width: 12),
              part(_month, l10n.dobMonth, 2, 'dob-month'),
              const SizedBox(width: 12),
              part(_year, l10n.dobYear, 4, 'dob-year'),
            ]),
            ErrorText(_error),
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
  Widget build(BuildContext context) => StepScaffold(
        title: title,
        body: body,
        bottom: action == null ? null : FilledButton(key: const Key('message-action'), onPressed: onAction, child: Text(action!)),
        children: const [],
      );
}
