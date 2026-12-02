import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/secure_window.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';

/// Profile hub (M4): each section opens its own screen; one task per screen, large controls.
class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  Object? _error;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final state = AppScope.of(context);
    if (state.profile == null && _error == null) {
      state.loadProfile().catchError((Object e) {
        if (mounted) setState(() => _error = e);
        return state.profile ?? MyProfile(const {});
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final p = state.profile;
    void open(Widget screen) => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => screen));

    Widget section(String key, String title, bool needsAttention, Widget screen) => Card(
          child: ListTile(
            key: Key(key),
            minVerticalPadding: 16,
            title: Text(title, style: Theme.of(context).textTheme.titleLarge),
            trailing: Icon(needsAttention ? Icons.error_outline : Icons.chevron_right, semanticLabel: ''),
            onTap: () => open(screen),
          ),
        );

    final cardMissing = p == null ? true : p.missing.any((m) => m != 'details');
    final photoProblem = p?.photos.any((x) => x['status'] == 'rejected') ?? false;
    final lineProblem = p?.oneLine['status'] == 'rejected';
    return StepScaffold(
      title: l10n.profileTitle,
      body: p == null ? null : (p.complete ? l10n.profileComplete : l10n.profileIncomplete),
      onBack: () => Navigator.of(context).maybePop(),
      children: [
        if (p == null && _error == null) const Center(child: CircularProgressIndicator()),
        ErrorText(_error == null ? null : errorMessage(l10n, _error!)),
        if (p != null) ...[
          section('section-details', l10n.sectionDetails, p.missing.contains('details'), const DetailsScreen()),
          section('section-card', l10n.sectionCard, cardMissing, const ChapterCardScreen()),
          section('section-one-line', l10n.sectionOneLine, lineProblem, const OneLineScreen()),
          section('section-photos', l10n.sectionPhotos, photoProblem, const PhotosScreen()),
          section('section-visibility', l10n.sectionVisibility, false, const VisibilityScreen()),
        ],
      ],
    );
  }
}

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
      await AppScope.of(context).saveDetails(
          familyName: _family.text.trim().isEmpty ? null : _family.text.trim(),
          city: _city ?? '',
          languages: _languages.toList(),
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
    return StepScaffold(
      title: l10n.sectionDetails,
      onBack: () => Navigator.of(context).maybePop(),
      bottom: BusyButton(key: const Key('save-details'), label: l10n.saveButton, busy: _busy, onPressed: _save),
      children: [
        TextField(key: const Key('family-name'), controller: _family, maxLength: 80, decoration: InputDecoration(labelText: l10n.familyNameLabel)),
        const SizedBox(height: 16),
        DropdownButtonFormField<String>(
          key: const Key('city'),
          initialValue: _city,
          isExpanded: true,
          decoration: InputDecoration(labelText: l10n.cityLabel),
          items: [for (final c in state.cities) DropdownMenuItem(value: c['code'] as String, child: Text(c['name'] as String))],
          onChanged: (v) => setState(() => _city = v),
        ),
        const SizedBox(height: 24),
        Text(l10n.languagesLabel, style: Theme.of(context).textTheme.titleLarge),
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final e in _languageNames.entries)
            FilterChip(
              key: Key('lang-${e.key}'),
              label: Text(e.value),
              selected: _languages.contains(e.key),
              onSelected: (on) => setState(() => on ? _languages.add(e.key) : _languages.remove(e.key)),
            ),
        ]),
        const SizedBox(height: 24),
        TextField(key: const Key('community'), controller: _community, maxLength: 40, decoration: InputDecoration(labelText: l10n.communityLabel)),
        ErrorText(_error == null ? null : (_error is ApiException ? ((_error as ApiException).data['title'] as String? ?? errorMessage(l10n, _error!)) : errorMessage(l10n, _error!))),
      ],
    );
  }
}

/// The Chapter Card, one question per screen (large-text friendly). Required questions come first.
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

  late final Map<String, Object?> _answers;
  int _step = 0;
  bool _busy = false;
  Object? _error;

  @override
  void initState() {
    super.initState();
    final f = AppScope.read(context).profile!.fields;
    _answers = {
      for (final k in _options.keys) k: k == 'non_negotiables' ? List<String>.from((f[k] as List<dynamic>?) ?? const []) : f[k],
    };
  }

  List<String> get _steps => [
        'marital_status', 'children',
        if ((int.tryParse('${_answers['children'] ?? 0}') ?? 0) > 0) 'children_live_with',
        'living_arrangement', 'relocation', 'obligations', 'non_negotiables',
      ];

  Future<void> _save() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await AppScope.of(context).saveChapterCard({
        'maritalStatus': _answers['marital_status'],
        'children': int.tryParse('${_answers['children']}'),
        'childrenLiveWith': _answers['children_live_with'],
        'livingArrangement': _answers['living_arrangement'],
        'obligations': _answers['obligations'],
        'relocation': _answers['relocation'],
        'nonNegotiables': _answers['non_negotiables'],
      });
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
    final field = steps[_step.clamp(0, steps.length - 1)];
    final multi = field == 'non_negotiables';
    final optional = field == 'obligations' || multi;
    final answered = optional || _answers[field] != null;
    final last = _step >= steps.length - 1;
    String valueLabel(String v) => label(l10n, field == 'children' ? 'v_children_$v' : 'v_$v');

    return StepScaffold(
      title: label(l10n, 'q_$field'),
      onBack: () => _step == 0 ? Navigator.of(context).maybePop() : setState(() => _step--),
      bottom: last
          ? BusyButton(key: const Key('save-card'), label: l10n.saveButton, busy: _busy, onPressed: _save)
          : FilledButton(key: const Key('card-next'), onPressed: answered ? () => setState(() => _step++) : null, child: Text(l10n.nextButton)),
      children: [
        if (multi)
          for (final v in _options[field]!)
            CheckboxListTile(
              key: Key('opt-$v'),
              title: Text(valueLabel(v)),
              value: (_answers[field] as List<String>).contains(v),
              onChanged: (on) => setState(() {
                final list = _answers[field] as List<String>;
                on == true ? list.add(v) : list.remove(v);
              }),
            )
        else
          RadioGroup<String>(
            groupValue: _answers[field]?.toString(),
            onChanged: (x) => setState(() => _answers[field] = x),
            child: Column(children: [
              for (final v in _options[field]!) RadioListTile<String>(key: Key('opt-$v'), title: Text(valueLabel(v)), value: v),
            ]),
          ),
        ErrorText(_error == null ? null : errorMessage(l10n, _error!)),
      ],
    );
  }
}

class OneLineScreen extends StatefulWidget {
  const OneLineScreen({super.key});

  @override
  State<OneLineScreen> createState() => _OneLineScreenState();
}

class _OneLineScreenState extends State<OneLineScreen> {
  late final TextEditingController _text;
  final _appeal = TextEditingController();
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _text = TextEditingController(text: AppScope.read(context).profile!.oneLine['text'] as String? ?? '');
  }

  @override
  void dispose() {
    _text.dispose();
    _appeal.dispose();
    super.dispose();
  }

  Future<void> _run(Future<void> Function() action) async {
    setState(() => _busy = true);
    try {
      await action();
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
    return StepScaffold(
      title: l10n.q_one_line,
      body: l10n.oneLineHint,
      onBack: () => Navigator.of(context).maybePop(),
      bottom: BusyButton(key: const Key('save-line'), label: l10n.saveButton, busy: _busy, onPressed: () => _run(() => state.saveOneLine(_text.text))),
      children: [
        TextField(key: const Key('one-line'), controller: _text, maxLength: 140, maxLines: 3),
        if (status != null) Text(label(l10n, 'status_$status'), key: const Key('line-status'), style: Theme.of(context).textTheme.titleLarge),
        if (status == 'rejected' && reason != null) ...[
          const SizedBox(height: 8),
          Text(label(l10n, 'reason_$reason'), key: const Key('line-reason')),
          const SizedBox(height: 16),
          TextField(key: const Key('line-appeal-note'), controller: _appeal, maxLength: 500, decoration: InputDecoration(labelText: l10n.appealLabel)),
          OutlinedButton(key: const Key('line-appeal'), onPressed: _busy ? null : () => _run(() => state.appealOneLine(_appeal.text)), child: Text(l10n.appealPhotoButton)),
        ],
      ],
    );
  }
}

/// Per-field reveal rung (FR-20/FR-40): when each answer becomes visible to a match.
class VisibilityScreen extends StatefulWidget {
  const VisibilityScreen({super.key});

  @override
  State<VisibilityScreen> createState() => _VisibilityScreenState();
}

class _VisibilityScreenState extends State<VisibilityScreen> {
  late final Map<String, int> _rungs;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _rungs = Map.of(AppScope.read(context).profile!.rungs);
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    return StepScaffold(
      title: l10n.sectionVisibility,
      body: l10n.visibilityBody,
      onBack: () => Navigator.of(context).maybePop(),
      bottom: BusyButton(
        key: const Key('save-visibility'),
        label: l10n.saveButton,
        busy: _busy,
        onPressed: () async {
          setState(() => _busy = true);
          final nav = Navigator.of(context);
          try {
            await state.saveVisibility({for (final e in _rungs.entries) if (e.key != 'marital_status') e.key: e.value});
            nav.pop();
          } finally {
            if (mounted) setState(() => _busy = false);
          }
        },
      ),
      children: [
        for (final field in _rungs.keys.where((f) => f != 'marital_status')) ...[
          Text(label(l10n, 'q_$field'), style: Theme.of(context).textTheme.titleLarge),
          DropdownButton<int>(
            key: Key('rung-$field'),
            isExpanded: true,
            value: _rungs[field],
            items: [for (var r = 0; r <= 4; r++) DropdownMenuItem(value: r, child: Text(label(l10n, 'rung_$r')))],
            onChanged: (v) => setState(() => _rungs[field] = v!),
          ),
          const SizedBox(height: 16),
        ],
      ],
    );
  }
}

/// Photos with their review status; a rejected one shows why and how to fix or appeal (FR-61).
class PhotosScreen extends StatefulWidget {
  const PhotosScreen({super.key});

  @override
  State<PhotosScreen> createState() => _PhotosScreenState();
}

class _PhotosScreenState extends State<PhotosScreen> {
  bool _busy = false;
  Object? _error;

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
    final photos = state.profile!.photos;
    return SecureScreen(
      child: StepScaffold(
        title: l10n.sectionPhotos,
        body: l10n.photosBody,
        onBack: () => Navigator.of(context).maybePop(),
        bottom: photos.length >= 6
            ? null
            : BusyButton(
                key: const Key('add-photo'),
                label: l10n.addPhotoButton,
                busy: _busy,
                onPressed: () => _run(() async {
                  final file = await state.picker.gallery();
                  if (file != null) await state.uploadPhoto(file);
                }),
              ),
        children: [
          for (final p in photos)
            Card(
              key: Key('photo-${p['id']}'),
              child: Padding(
                padding: const EdgeInsets.all(12),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  _OwnPhoto(id: p['id'] as String),
                  const SizedBox(height: 8),
                  Text(label(l10n, 'status_${p['status']}'), style: Theme.of(context).textTheme.titleLarge),
                  if (p['status'] == 'rejected' && p['reasonCode'] != null) ...[
                    Text(label(l10n, 'reason_${p['reasonCode']}'), key: Key('photo-reason-${p['id']}')),
                    OutlinedButton(
                      key: Key('photo-appeal-${p['id']}'),
                      onPressed: _busy ? null : () => _run(() => state.appealPhoto(p['id'] as String, '')),
                      child: Text(l10n.appealPhotoButton),
                    ),
                  ],
                  TextButton(
                    key: Key('photo-delete-${p['id']}'),
                    onPressed: _busy ? null : () => _run(() => state.deletePhoto(p['id'] as String)),
                    child: Text(l10n.deletePhotoButton),
                  ),
                ]),
              ),
            ),
          ErrorText(_error == null ? null : errorMessage(l10n, _error!)),
        ],
      ),
    );
  }
}

class _OwnPhoto extends StatelessWidget {
  const _OwnPhoto({required this.id});

  final String id;

  @override
  Widget build(BuildContext context) {
    final (url, headers) = AppScope.of(context).ownPhoto(id);
    return AspectRatio(
      aspectRatio: 4 / 5,
      child: Image.network(url, headers: headers, fit: BoxFit.cover, semanticLabel: '',
          errorBuilder: (_, _, _) => const ColoredBox(color: Color(0xFFE0E0E0))),
    );
  }
}
