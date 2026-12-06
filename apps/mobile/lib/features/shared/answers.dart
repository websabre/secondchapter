import '../../l10n/gen/app_localizations.dart';
import '../../widgets/labels.dart';

// Words for the Chapter Card as the API projects it (ProfileProjection), shared by the member's own preview
// (slice C) and the cards of other people (slices D and E).

/// The languages a member can speak or look for, each written in its own script.
const languageNames = {'te': 'తెలుగు', 'en': 'English', 'hi': 'हिन्दी', 'ur': 'اردو', 'ta': 'தமிழ்', 'kn': 'ಕನ್ನಡ', 'mr': 'मराठी', 'or': 'ଓଡ଼ିଆ'};

/// The words for one answer: "2 children", "With my parents".
String answerText(AppLocalizations l10n, String field, String value) => label(l10n, field == 'children' ? 'v_children_$value' : 'v_$value');

/// A projected field as words; a list ("what matters most") is joined with commas.
String fieldText(AppLocalizations l10n, Map<String, dynamic> f) {
  final field = f['field'] as String;
  final values = (f['values'] as List<dynamic>?)?.cast<String>();
  return values != null ? values.map((v) => answerText(l10n, field, v)).join(', ') : answerText(l10n, field, f['value'] as String);
}

/// The fields shown as question and answer: every projected field except the one line, which sits on the card.
List<Map<String, dynamic>> answerFields(Map<String, dynamic> card) =>
    [for (final f in (card['fields'] as List<dynamic>).cast<Map<String, dynamic>>()) if (f['field'] != 'one_line') f];

/// The one line, if shared at this step.
String? oneLineOf(Map<String, dynamic> card) =>
    (card['fields'] as List<dynamic>).cast<Map<String, dynamic>>().where((f) => f['field'] == 'one_line').map((f) => f['value'] as String?).firstOrNull;

/// Whole days since an API timestamp, for "Active 3 days ago"; 0 when unknown.
int daysSince(String? iso) => iso == null ? 0 : DateTime.now().toUtc().difference(DateTime.parse(iso)).inDays.clamp(0, 365);
