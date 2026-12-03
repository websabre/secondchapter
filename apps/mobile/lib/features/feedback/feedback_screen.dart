import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../widgets/common.dart';

/// M9 in-app feedback: one question, five large labelled answers, an optional note and an opt-in to be
/// contacted. Anonymous by default; the server stores the member only when "contact me" is on.
class FeedbackScreen extends StatefulWidget {
  const FeedbackScreen({super.key, this.feedbackContext = 'general'});

  final String feedbackContext;

  @override
  State<FeedbackScreen> createState() => _FeedbackScreenState();
}

class _FeedbackScreenState extends State<FeedbackScreen> {
  final _text = TextEditingController();
  int? _rating;
  bool _contactMe = false;
  bool _sending = false;
  String? _error;

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    final l10n = AppLocalizations.of(context);
    if (_rating == null) {
      setState(() => _error = l10n.feedbackPickRating);
      return;
    }
    setState(() {
      _sending = true;
      _error = null;
    });
    try {
      await AppScope.read(context).sendFeedback(
          rating: _rating!, text: _text.text.trim().isEmpty ? null : _text.text.trim(), context: widget.feedbackContext, contactMe: _contactMe);
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(l10n.feedbackThanks)));
      Navigator.of(context).pop(true);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = errorMessage(l10n, e));
    } finally {
      if (mounted) setState(() => _sending = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final labels = [l10n.feedbackRating1, l10n.feedbackRating2, l10n.feedbackRating3, l10n.feedbackRating4, l10n.feedbackRating5];
    return StepScaffold(
      title: l10n.feedbackTitle,
      body: l10n.feedbackBody,
      onBack: () => Navigator.of(context).pop(false),
      children: [
        for (var i = 5; i >= 1; i--)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: RadioListTile<int>(
              key: Key('rating-$i'),
              value: i,
              // ignore: deprecated_member_use
              groupValue: _rating,
              // ignore: deprecated_member_use
              onChanged: (v) => setState(() {
                _rating = v;
                _error = null;
              }),
              title: Text(labels[i - 1]),
            ),
          ),
        const SizedBox(height: 8),
        TextField(
          key: const Key('feedback-text'),
          controller: _text,
          maxLength: 1000,
          minLines: 3,
          maxLines: 6,
          decoration: InputDecoration(labelText: l10n.feedbackTextLabel, border: const OutlineInputBorder()),
        ),
        SwitchListTile(
          key: const Key('feedback-contact'),
          contentPadding: EdgeInsets.zero,
          title: Text(l10n.feedbackContactMe),
          value: _contactMe,
          onChanged: (v) => setState(() => _contactMe = v),
        ),
        if (_error != null)
          Padding(
            padding: const EdgeInsets.only(top: 8),
            child: Text(_error!, key: const Key('feedback-error'), style: TextStyle(color: Theme.of(context).colorScheme.error)),
          ),
        const SizedBox(height: 16),
        FilledButton(key: const Key('feedback-send'), onPressed: _sending ? null : _send, child: Text(l10n.feedbackSend)),
      ],
    );
  }
}

/// Asks once, gently, when the server says it is time. "Not now" is remembered for a month.
Future<void> maybeAskForFeedback(BuildContext context) async {
  final state = AppScope.read(context);
  final ({bool show, String context}) prompt;
  try {
    prompt = await state.feedbackPrompt();
  } on Object {
    return; // never block the app on this
  }
  if (!prompt.show || !context.mounted) return;
  final l10n = AppLocalizations.of(context);
  final yes = await showDialog<bool>(
    context: context,
    builder: (dialogContext) => AlertDialog(
      title: Text(l10n.feedbackPromptTitle),
      content: Text(l10n.feedbackPromptBody),
      actions: [
        TextButton(key: const Key('feedback-later'), onPressed: () => Navigator.pop(dialogContext, false), child: Text(l10n.feedbackPromptLater)),
        FilledButton(key: const Key('feedback-yes'), onPressed: () => Navigator.pop(dialogContext, true), child: Text(l10n.feedbackPromptYes)),
      ],
    ),
  );
  if (!context.mounted) return;
  final sent = yes == true &&
      (await Navigator.of(context).push<bool>(MaterialPageRoute(builder: (_) => FeedbackScreen(feedbackContext: prompt.context))) ?? false);
  if (!sent) {
    await state.dismissFeedback().catchError((Object _) {});
  }
}
