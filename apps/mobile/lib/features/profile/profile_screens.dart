import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/document_picker.dart';
import '../../services/secure_window.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';

// Slice C screens (docs/ui/screens/C-profile.md): the profile hub, details, the Chapter Card with "Who sees this"
// on each answer, the one line, photos, who sees what, and the preview of what a match sees.

/// The five plain-words Reveal Ladder steps, from "Everyone who sees your card" to "Only on your full card".
List<String> _rungLabels(AppLocalizations l10n) => [for (var r = 0; r <= 4; r++) label(l10n, 'rung_$r')];

/// The words for an answer: "2 children", "With my parents".
String _answer(AppLocalizations l10n, String field, String value) => label(l10n, field == 'children' ? 'v_children_$value' : 'v_$value');

String? _apiTitle(Object e) => e is ApiException ? e.data['title'] as String? : null;

Widget _errorBanner(AppLocalizations l10n, Object? error) => error == null
    ? const SizedBox.shrink()
    : Padding(
        padding: const EdgeInsets.only(top: AppSpace.l),
        child: Semantics(
          liveRegion: true,
          child: AppBanner(key: const Key('error'), kind: BannerKind.error, message: _apiTitle(error) ?? errorMessage(l10n, error)),
        ),
      );

/// C1: the profile hub. Each part opens its own screen; its state is in words; the parts line says how much is
/// filled in without pressure; the main action shows the profile as a match sees it.
class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  Object? _error;

  @override
  void initState() {
    super.initState();
    if (AppScope.read(context).profile == null) _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      await AppScope.read(context).loadProfile();
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final p = state.profile;
    void open(Widget screen) => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => screen));
    void back() => Navigator.of(context).maybePop();

    if (p == null) {
      final e = _error;
      return StepPage(
        title: l10n.profileTitle,
        onBack: back,
        topActions: const [LanguageButton()],
        children: [
          if (e != null)
            ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)
          else
            const LoadingSkeleton(rows: 4),
        ],
      );
    }

    final details = p.missing.contains('details') ? _Part.todo : _Part.done;
    final card = p.missing.any((m) => m != 'details') ? _Part.todo : _Part.done;
    final line = switch ((p.oneLine['text'] as String?)?.isNotEmpty ?? false ? p.oneLine['status'] as String? : null) {
      null => _Part.todo,
      'rejected' => _Part.fix,
      'pending' || 'appealed' => _Part.review,
      _ => _Part.done,
    };
    final statuses = p.photos.map((x) => x['status'] as String?).toList();
    final photos = statuses.contains('rejected')
        ? _Part.fix
        : statuses.any((s) => s == 'pending' || s == 'appealed')
            ? _Part.review
            : statuses.isEmpty
                ? _Part.none
                : _Part.done;
    final parts = [details, card, line, photos];
    final filled = parts.where((x) => x == _Part.done || x == _Part.review).length;

    String words(_Part part) => switch (part) {
          _Part.done => l10n.sectionStatusDone,
          _Part.todo => l10n.sectionStatusTodo,
          _Part.fix => l10n.sectionStatusFix,
          _Part.review => l10n.sectionStatusReview,
          _Part.none => l10n.sectionStatusNone,
        };
    Widget row(String key, String title, _Part? part, Widget screen) =>
        SectionRow(key: Key(key), title: title, state: part == null ? l10n.visibilitySubtitle : words(part), attention: part == _Part.fix, onTap: () => open(screen));

    return StepPage(
      title: l10n.profileTitle,
      body: p.complete ? l10n.profileComplete : l10n.profileIncomplete,
      onBack: back,
      topActions: const [LanguageButton()],
      primary: PrimaryButton(
        key: const Key('open-preview'),
        label: l10n.previewProfileButton,
        icon: Icons.visibility_outlined,
        onPressed: () => open(const ProfilePreviewScreen()),
      ),
      children: [
        Semantics(
          key: const Key('profile-parts'),
          child: Text(l10n.profilePartsDone(filled, parts.length), style: text.titleMedium),
        ),
        if (filled < parts.length) Text(l10n.profileNoRush, style: text.bodyMedium),
        const SizedBox(height: AppSpace.xl),
        row('section-details', l10n.sectionDetails, details, const DetailsScreen()),
        row('section-card', l10n.sectionCard, card, const ChapterCardScreen()),
        row('section-one-line', l10n.sectionOneLine, line, const OneLineScreen()),
        row('section-photos', l10n.sectionPhotos, photos, const PhotosScreen()),
        row('section-visibility', l10n.sectionVisibility, null, const VisibilityScreen()),
      ],
    );
  }
}

enum _Part { done, todo, fix, review, none }

/// C2: city, languages, family name and community, each saying who sees it.
class DetailsScreen extends StatefulWidget {
  const DetailsScreen({super.key});

  @override
  State<DetailsScreen> createState() => _DetailsScreenState();
}

class _DetailsScreenState extends State<DetailsScreen> {
  late final TextEditingController _family;
  late final TextEditingController _community;
  String? _city;
  late Set<String> _languages;
  Object? _error;
  bool _busy = false;

  // Each language in its own script, as the member would write it.
  static const _languageNames = {'te': 'తెలుగు', 'en': 'English', 'hi': 'हिन्दी', 'ur': 'اردو', 'ta': 'தமிழ்', 'kn': 'ಕನ್ನಡ', 'mr': 'मराठी', 'or': 'ଓଡ଼ିଆ'};

  @override
  void initState() {
    super.initState();
    final p = AppScope.read(context).profile!;
    _family = TextEditingController(text: p.familyName ?? '');
    _community = TextEditingController(text: p.community ?? '');
    _city = p.city;
    _languages = p.languages.toSet();
  }

  @override
  void dispose() {
    _family.dispose();
    _community.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppScope.read(context).saveDetails(
          familyName: _family.text.trim().isEmpty ? null : _family.text.trim(),
          city: _city ?? '',
          languages: [for (final code in _languageNames.keys) if (_languages.contains(code)) code],
          community: _community.text);
      if (mounted) Navigator.of(context).pop();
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
    return StepPage(
      title: l10n.sectionDetails,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('save-details'), label: l10n.saveButton, busy: _busy, onPressed: _save),
      children: [
        PickerField(
          fieldKey: const Key('city'),
          label: l10n.cityLabel,
          helper: l10n.cityHelper,
          value: _city,
          options: [for (final c in state.cities) (c['code'] as String, c['name'] as String)],
          onChanged: (v) => setState(() => _city = v),
        ),
        const SizedBox(height: AppSpace.xl),
        Text(l10n.languagesLabel, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: AppSpace.s),
        OptionList(
          multiple: true,
          keyPrefix: 'lang-',
          options: [for (final e in _languageNames.entries) (e.key, e.value)],
          selected: _languages,
          onChanged: (code) => setState(() => _languages.contains(code) ? _languages.remove(code) : _languages.add(code)),
        ),
        const SizedBox(height: AppSpace.xl),
        InputField(
          fieldKey: const Key('family-name'),
          label: l10n.familyNameLabel,
          helper: l10n.familyNameHelper,
          controller: _family,
          maxLength: 80,
          textCapitalization: TextCapitalization.words,
        ),
        const SizedBox(height: AppSpace.xl),
        InputField(fieldKey: const Key('community'), label: l10n.communityLabel, helper: l10n.communityHelper, controller: _community, maxLength: 40),
        _errorBanner(l10n, _error),
      ],
    );
  }
}

/// C3: the Chapter Card, one question per screen, each with "Who sees this". Required questions come first;
/// the custody question appears only when there are children. Saved once, at the end.
class ChapterCardScreen extends StatefulWidget {
  const ChapterCardScreen({super.key});

  @override
  State<ChapterCardScreen> createState() => _ChapterCardScreenState();
}

class _ChapterCardScreenState extends State<ChapterCardScreen> {
  static const _options = <String, List<String>>{
    'marital_status': ['divorced', 'widowed', 'legally_separated'],
    'children': ['0', '1', '2', '3'],
    'children_live_with': ['with_me', 'with_other_parent', 'shared', 'grown_up'],
    'living_arrangement': ['alone', 'with_children', 'with_parents', 'with_family', 'other'],
    'relocation': ['willing', 'within_state', 'not_willing'],
    'obligations': ['none', 'under_10k', 'from_10k_to_25k', 'from_25k_to_50k', 'over_50k'],
    'non_negotiables': ['accepts_my_children', 'no_more_children', 'wants_children', 'no_smoking', 'no_drinking', 'vegetarian', 'same_city', 'lives_with_my_parents'],
  };

  /// The server refuses more than this many "what matters most" picks.
  static const _maxNonNegotiables = 5;

  late final Map<String, Object?> _answers;
  late final Map<String, int> _rungs;
  late final Map<String, int> _savedRungs;
  int _step = 0;
  bool _busy = false;
  Object? _error;

  @override
  void initState() {
    super.initState();
    final p = AppScope.read(context).profile!;
    final f = p.fields;
    _answers = {
      for (final k in _options.keys) k: k == 'non_negotiables' ? List<String>.from((f[k] as List<dynamic>?) ?? const []) : f[k],
    };
    _savedRungs = Map.of(p.rungs);
    _rungs = Map.of(p.rungs);
  }

  List<String> get _steps => [
        'marital_status', 'children',
        if ((int.tryParse('${_answers['children'] ?? 0}') ?? 0) > 0) 'children_live_with',
        'living_arrangement', 'relocation', 'obligations', 'non_negotiables',
      ];

  Future<void> _save() async {
    final state = AppScope.read(context);
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await state.saveChapterCard({
        'maritalStatus': _answers['marital_status'],
        'children': int.tryParse('${_answers['children']}'),
        'childrenLiveWith': _answers['children_live_with'],
        'livingArrangement': _answers['living_arrangement'],
        'obligations': _answers['obligations'],
        'relocation': _answers['relocation'],
        'nonNegotiables': _answers['non_negotiables'],
      });
      final changed = {for (final e in _rungs.entries) if (e.key != 'marital_status' && _savedRungs[e.key] != e.value) e.key: e.value};
      if (changed.isNotEmpty) await state.saveVisibility(changed);
      if (mounted) Navigator.of(context).pop();
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final steps = _steps;
    final index = _step.clamp(0, steps.length - 1);
    final field = steps[index];
    final multi = field == 'non_negotiables';
    final optional = field == 'obligations' || multi;
    final answered = optional || _answers[field] != null;
    final last = index >= steps.length - 1;
    final picks = multi ? _answers[field] as List<String> : const <String>[];
    final atLimit = multi && picks.length >= _maxNonNegotiables;

    return StepPage(
      title: label(l10n, 'q_$field'),
      step: (index + 1, steps.length),
      stepLabel: l10n.questionProgress(index + 1, steps.length),
      onBack: () => index == 0 ? Navigator.of(context).maybePop() : setState(() => _step = index - 1),
      topActions: const [LanguageButton()],
      primary: last
          ? PrimaryButton(key: const Key('save-card'), label: l10n.saveButton, busy: _busy, onPressed: _save)
          : PrimaryButton(key: const Key('card-next'), label: l10n.nextButton, onPressed: answered ? () => setState(() => _step = index + 1) : null),
      children: [
        OptionList(
          multiple: multi,
          options: [for (final v in _options[field]!) (v, _answer(l10n, field, v))],
          selected: multi ? picks.toSet() : {if (_answers[field] != null) '${_answers[field]}'},
          isEnabled: multi ? (v) => picks.contains(v) || !atLimit : null,
          onChanged: (v) => setState(() {
            if (multi) {
              picks.contains(v) ? picks.remove(v) : picks.add(v);
            } else {
              _answers[field] = v;
            }
          }),
        ),
        if (atLimit) ...[
          const SizedBox(height: AppSpace.s),
          AppBanner(key: const Key('limit'), kind: BannerKind.info, message: l10n.nonNegotiablesLimit),
        ],
        const SizedBox(height: AppSpace.l),
        RungChooser(
          key: Key('who-sees-$field'),
          changeKey: const Key('rung-change'),
          rung: _rungs[field] ?? 0,
          rungLabels: _rungLabels(l10n),
          lockedReason: field == 'marital_status' ? l10n.rungLocked : null,
          onChanged: (r) => setState(() => _rungs[field] = r),
        ),
        _errorBanner(l10n, _error),
      ],
    );
  }
}

/// C4: the one line, its review state with the reason and an appeal, and who sees it.
class OneLineScreen extends StatefulWidget {
  const OneLineScreen({super.key});

  @override
  State<OneLineScreen> createState() => _OneLineScreenState();
}

class _OneLineScreenState extends State<OneLineScreen> {
  late final TextEditingController _text;
  final _appeal = TextEditingController();
  late int _rung;
  bool _busy = false;
  Object? _error;

  @override
  void initState() {
    super.initState();
    final p = AppScope.read(context).profile!;
    _text = TextEditingController(text: p.oneLine['text'] as String? ?? '');
    _rung = p.rungs['one_line'] ?? 0;
  }

  @override
  void dispose() {
    _text.dispose();
    _appeal.dispose();
    super.dispose();
  }

  Future<void> _run(Future<void> Function() action) async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await action();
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
    final line = state.profile!.oneLine;
    final status = line['status'] as String?;
    final reason = line['reasonCode'] as String?;
    return StepPage(
      title: l10n.q_one_line,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('save-line'), label: l10n.saveButton, busy: _busy, onPressed: () => _run(() => state.saveOneLine(_text.text))),
      children: [
        InputField(fieldKey: const Key('one-line'), label: l10n.q_one_line, helper: l10n.oneLineHint, controller: _text, maxLength: 140, maxLines: 3, showCounter: true),
        if (status != null) ...[
          const SizedBox(height: AppSpace.l),
          ModerationBanner(
            key: const Key('line-status'),
            status: status,
            statusLabel: label(l10n, 'status_$status'),
            reason: status == 'rejected' && reason != null ? label(l10n, 'reason_$reason') : null,
            child: status == 'rejected'
                ? Column(
                    key: const Key('line-reason'),
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      InputField(fieldKey: const Key('line-appeal-note'), label: l10n.appealLabel, controller: _appeal, maxLength: 500, maxLines: 3),
                      const SizedBox(height: AppSpace.m),
                      SecondaryButton(
                        key: const Key('line-appeal'),
                        label: l10n.appealPhotoButton,
                        onPressed: _busy ? null : () => _run(() => state.appealOneLine(_appeal.text)),
                      ),
                    ],
                  )
                : null,
          ),
        ],
        const SizedBox(height: AppSpace.l),
        RungChooser(
          key: const Key('who-sees-one_line'),
          changeKey: const Key('rung-change'),
          rung: _rung,
          rungLabels: _rungLabels(l10n),
          onChanged: (r) {
            setState(() => _rung = r);
            _run(() => state.saveVisibility({'one_line': r}));
          },
        ),
        _errorBanner(l10n, _error),
      ],
    );
  }
}

/// C6: when each answer becomes visible to a match, all on one screen. Marital status is always on the card.
class VisibilityScreen extends StatefulWidget {
  const VisibilityScreen({super.key});

  @override
  State<VisibilityScreen> createState() => _VisibilityScreenState();
}

class _VisibilityScreenState extends State<VisibilityScreen> {
  late final Map<String, int> _rungs;
  bool _busy = false;
  Object? _error;

  @override
  void initState() {
    super.initState();
    _rungs = Map.of(AppScope.read(context).profile!.rungs);
  }

  Future<void> _save() async {
    final state = AppScope.read(context);
    final nav = Navigator.of(context);
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await state.saveVisibility({for (final e in _rungs.entries) if (e.key != 'marital_status') e.key: e.value});
      nav.pop();
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final labels = _rungLabels(l10n);
    return StepPage(
      title: l10n.sectionVisibility,
      body: l10n.visibilityBody,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('save-visibility'), label: l10n.saveButton, busy: _busy, onPressed: _save),
      children: [
        for (final field in _rungs.keys) ...[
          RungChooser(
            key: Key('who-sees-$field'),
            changeKey: Key('rung-$field'),
            title: label(l10n, 'q_$field'),
            rung: _rungs[field]!,
            rungLabels: labels,
            lockedReason: field == 'marital_status' ? l10n.rungLocked : null,
            onChanged: (r) => setState(() => _rungs[field] = r),
          ),
          const SizedBox(height: AppSpace.m),
        ],
        _errorBanner(l10n, _error),
      ],
    );
  }
}

/// C5: photos with their review state, the reason and an appeal when one isn't approved, and a preview before
/// a new one is sent. Runs under FLAG_SECURE.
class PhotosScreen extends StatefulWidget {
  const PhotosScreen({super.key});

  @override
  State<PhotosScreen> createState() => _PhotosScreenState();
}

class _PhotosScreenState extends State<PhotosScreen> {
  ({PickedFile file, Future<PickedFile?> Function() pick, bool camera})? _pending;
  bool _busy = false;
  Object? _error;

  static const _maxPhotos = 6;

  Future<void> _run(Future<void> Function() action) async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await action();
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _pick(Future<PickedFile?> Function() pick, {required bool camera}) async {
    setState(() => _error = null);
    final file = await pick();
    if (file == null || !mounted) return;
    setState(() => _pending = (file: file, pick: pick, camera: camera));
  }

  Future<void> _delete(String id) async {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.read(context);
    final yes = await showConfirmDialog(
      context,
      title: l10n.deletePhotoConfirmTitle,
      consequences: [l10n.deletePhotoConsequence],
      confirmLabel: l10n.deletePhotoButton,
      cancelLabel: l10n.cancelButton,
      destructive: true,
    );
    if (yes && mounted) await _run(() => state.deletePhoto(id));
  }

  @override
  Widget build(BuildContext context) => SecureScreen(child: _pending == null ? _list(context) : _preview(context));

  Widget _preview(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final p = _pending!;
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) setState(() => _pending = null);
      },
      child: StepPage(
        title: l10n.photoPreviewTitle,
        onBack: () => setState(() => _pending = null),
        topActions: const [LanguageButton()],
        primary: PrimaryButton(
          key: const Key('photo-use'),
          label: l10n.photoUseButton,
          busy: _busy,
          onPressed: () => _run(() async {
            await state.uploadPhoto(p.file);
            _pending = null;
          }),
        ),
        secondary: SecondaryButton(
          key: const Key('photo-retake'),
          label: p.camera ? l10n.previewRetakePhoto : l10n.previewRetakeFile,
          icon: p.camera ? Icons.photo_camera_outlined : Icons.photo_library_outlined,
          onPressed: _busy ? null : () => _pick(p.pick, camera: p.camera),
        ),
        children: [
          FilePreview(bytes: p.file.bytes, isPdf: false),
          _errorBanner(l10n, _error),
        ],
      ),
    );
  }

  Widget _list(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final photos = state.profile!.photos;
    final full = photos.length >= _maxPhotos;
    return StepPage(
      title: l10n.sectionPhotos,
      body: l10n.photosBody,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      children: [
        IconLine(icon: Icons.blur_on, text: l10n.photosWhoSees),
        IconLine(icon: Icons.person_outline, text: l10n.photoTipJustYou),
        IconLine(icon: Icons.event_outlined, text: l10n.photoTipRecent),
        const SizedBox(height: AppSpace.s),
        for (final (i, p) in photos.indexed) ...[
          _OwnPhotoCard(
            key: Key('photo-${p['id']}'),
            photo: p,
            index: i + 1,
            total: photos.length,
            busy: _busy,
            onAppeal: () => _run(() => state.appealPhoto(p['id'] as String, '')),
            onDelete: () => _delete(p['id'] as String),
          ),
          const SizedBox(height: AppSpace.l),
        ],
        if (full)
          AppBanner(kind: BannerKind.info, message: l10n.photosMax)
        else ...[
          SecondaryButton(
            key: const Key('photo-camera'),
            label: l10n.takePhotoButton,
            icon: Icons.photo_camera_outlined,
            onPressed: _busy ? null : () => _pick(() => state.picker.camera(selfie: true), camera: true),
          ),
          const SizedBox(height: AppSpace.m),
          SecondaryButton(
            key: const Key('add-photo'),
            label: l10n.choosePhotoButton,
            icon: Icons.photo_library_outlined,
            onPressed: _busy ? null : () => _pick(state.picker.gallery, camera: false),
          ),
        ],
        _errorBanner(l10n, _error),
      ],
    );
  }
}

class _OwnPhotoCard extends StatelessWidget {
  const _OwnPhotoCard({
    super.key,
    required this.photo,
    required this.index,
    required this.total,
    required this.busy,
    required this.onAppeal,
    required this.onDelete,
  });

  final Map<String, dynamic> photo;
  final int index;
  final int total;
  final bool busy;
  final VoidCallback onAppeal;
  final VoidCallback onDelete;

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final id = photo['id'] as String;
    final status = photo['status'] as String? ?? 'pending';
    final reason = photo['reasonCode'] as String?;
    final (url, headers) = state.ownPhoto(id);
    return Container(
      padding: const EdgeInsets.all(AppSpace.l),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.card),
        border: Border.all(color: AppColors.divider),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Semantics(
            image: true,
            label: l10n.ownPhotoLabel(index, total),
            child: ClipRRect(
              borderRadius: BorderRadius.circular(AppRadius.photo),
              child: AspectRatio(
                aspectRatio: 4 / 5,
                child: Image.network(
                  url,
                  headers: headers,
                  fit: BoxFit.cover,
                  excludeFromSemantics: true,
                  errorBuilder: (_, _, _) => const ColoredBox(
                    color: AppColors.muted,
                    child: Center(child: ScaledIcon(Icons.image_outlined, size: AppSize.iconLarge, color: AppColors.inkMuted)),
                  ),
                ),
              ),
            ),
          ),
          const SizedBox(height: AppSpace.m),
          ModerationBanner(
            key: Key(status == 'rejected' ? 'photo-reason-$id' : 'photo-status-$id'),
            status: status,
            statusLabel: label(l10n, 'status_$status'),
            reason: status == 'rejected' && reason != null ? label(l10n, 'reason_$reason') : null,
            child: status == 'rejected'
                ? SecondaryButton(key: Key('photo-appeal-$id'), label: l10n.appealPhotoButton, onPressed: busy ? null : onAppeal)
                : null,
          ),
          const SizedBox(height: AppSpace.s),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextAction(key: Key('photo-delete-$id'), label: l10n.deletePhotoButton, icon: Icons.delete_outline, destructive: true, onPressed: busy ? null : onDelete),
          ),
        ],
      ),
    );
  }
}

/// C7: the member's own card as a match sees it, at each Reveal Ladder step, from the server's projection.
class ProfilePreviewScreen extends StatefulWidget {
  const ProfilePreviewScreen({super.key});

  @override
  State<ProfilePreviewScreen> createState() => _ProfilePreviewScreenState();
}

class _ProfilePreviewScreenState extends State<ProfilePreviewScreen> {
  final _cache = <int, Map<String, dynamic>>{};
  int _rung = 0;
  Object? _error;

  @override
  void initState() {
    super.initState();
    _load(0);
  }

  Future<void> _load(int rung) async {
    setState(() {
      _rung = rung;
      _error = null;
    });
    if (_cache.containsKey(rung)) return;
    try {
      final card = await AppScope.read(context).previewProfile(rung);
      if (mounted) setState(() => _cache[rung] = card);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final card = _cache[_rung];
    final e = _error;

    final List<Widget> body;
    if (e != null) {
      body = [ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: () => _load(_rung))];
    } else if (card == null) {
      body = const [LoadingSkeleton(shape: SkeletonShape.card, rows: 1)];
    } else {
      final fields = (card['fields'] as List<dynamic>).cast<Map<String, dynamic>>();
      final shown = [for (final f in fields) if (f['field'] != 'one_line') f];
      final oneLine = fields.where((f) => f['field'] == 'one_line').map((f) => f['value'] as String?).firstOrNull;
      // Card answers the member has given (an empty "what matters most" counts as none), against those shown here.
      // The one line is left out of both counts: it shows on the card itself.
      final answered = state.profile?.fields.entries
              .where((e) => e.key != 'one_line' && e.value != null && !(e.value is List && (e.value as List).isEmpty))
              .length ??
          shown.length;
      final hidden = (answered - shown.length).clamp(0, answered);
      final photos = (card['photos'] as List<dynamic>).cast<Map<String, dynamic>>();
      // Step 0 hides photos. From step 1, a member with no approved photo shows the plain placeholder, not the
      // "appears when you both say yes" caption, which would be wrong at that step.
      final reveal = _rung == 0
          ? PhotoReveal.hidden
          : photos.isEmpty || photos.first['variant'] == 'clear'
              ? PhotoReveal.clear
              : PhotoReveal.blurred;
      final image = photos.isEmpty
          ? null
          : (() {
              final (url, headers) = state.ownPhoto(photos.first['id'] as String);
              return NetworkImage(url, headers: headers);
            })();
      String value(Map<String, dynamic> f) {
        final field = f['field'] as String;
        final values = (f['values'] as List<dynamic>?)?.cast<String>();
        return values != null ? values.map((v) => _answer(l10n, field, v)).join(', ') : _answer(l10n, field, f['value'] as String);
      }

      body = [
        ProfileCard(
          key: const Key('preview-card'),
          name: card['firstName'] as String? ?? '',
          age: card['age'] as int? ?? 0,
          city: card['city'] as String? ?? '',
          reveal: reveal,
          image: image,
          verified: card['verified'] as bool? ?? false,
          activeDaysAgo: 0,
          oneLine: oneLine,
          showActivity: false,
        ),
        const SizedBox(height: AppSpace.l),
        for (final f in shown) FieldRow(label: label(l10n, 'q_${f['field']}'), value: value(f)),
        if (card['familyName'] != null) FieldRow(label: l10n.previewFamilyName, value: card['familyName'] as String),
        if (card['phone'] != null) FieldRow(label: l10n.previewPhone, value: card['phone'] as String),
        if (card['community'] != null && (card['community'] as String).isNotEmpty) FieldRow(label: l10n.previewCommunity, value: card['community'] as String),
        const SizedBox(height: AppSpace.m),
        Text(l10n.previewHiddenCount(hidden), key: const Key('preview-hidden'), style: text.bodyLarge),
        const SizedBox(height: AppSpace.s),
        Text(l10n.previewActivityNote, style: text.bodyMedium),
      ];
    }

    return SecureScreen(
      child: StepPage(
        title: l10n.previewProfileTitle,
        body: l10n.previewProfileBody,
        onBack: () => Navigator.of(context).maybePop(),
        topActions: const [LanguageButton()],
        children: [
          RungIndicator(current: _rung),
          const SizedBox(height: AppSpace.m),
          NumberStepper(
            key: const Key('preview-rung'),
            label: l10n.previewRungLabel,
            value: _rung,
            min: 0,
            max: 4,
            lessLabel: l10n.stepperLess(l10n.previewRungLabel),
            moreLabel: l10n.stepperMore(l10n.previewRungLabel),
            onChanged: _load,
          ),
          const SizedBox(height: AppSpace.xl),
          ...body,
        ],
      ),
    );
  }
}
