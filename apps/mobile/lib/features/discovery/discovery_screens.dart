import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../home/updates_button.dart';
import '../messaging/messaging_screens.dart';
import '../shared/answers.dart';
import '../verification/verification_flow.dart';

// Slice D screens (docs/ui/screens/D-discovery.md): today's suggestions as vertical cards, a person's full card,
// and the filter sheet with a live count.

/// What the member chose on a card or on the full card.
enum _Action { like, pass, report }

/// D1: today's verified suggestions (FR-30), each with Interested, Not now and Report.
class SuggestionsScreen extends StatefulWidget {
  const SuggestionsScreen({super.key});

  @override
  State<SuggestionsScreen> createState() => _SuggestionsScreenState();
}

class _SuggestionsScreenState extends State<SuggestionsScreen> {
  List<Map<String, dynamic>>? _cards;
  Map<String, dynamic>? _filter;
  Object? _error;
  bool _needsBadge = false;
  String? _busyId;
  (BannerKind, String)? _notice;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final state = AppScope.read(context);
    setState(() {
      _cards = null;
      _error = null;
      _needsBadge = false;
    });
    try {
      final results = await Future.wait([state.today(), state.filters(), state.loadCities()]);
      if (mounted) {
        setState(() {
          _cards = results[0] as List<Map<String, dynamic>>;
          _filter = results[1] as Map<String, dynamic>;
        });
      }
    } on ApiException catch (e) {
      if (mounted) setState(() => e.code == 'verification_required' ? _needsBadge = true : _error = e);
    }
  }

  Future<void> _act(Map<String, dynamic> card, _Action action) async {
    final state = AppScope.read(context);
    final l10n = AppLocalizations.of(context);
    final id = card['memberId'] as String;
    final name = card['firstName'] as String? ?? '';
    if (action == _Action.report) {
      if (await showReportSheet(context, memberId: id) && mounted) setState(() => _cards!.remove(card));
      return;
    }
    setState(() => _busyId = id);
    try {
      final (BannerKind, String) notice;
      if (action == _Action.like) {
        notice = await state.like(id) == 'matched' ? (BannerKind.success, l10n.matchedMessage) : (BannerKind.success, l10n.likeSent);
      } else {
        await state.pass(id);
        notice = (BannerKind.info, l10n.passDone(name));
      }
      if (mounted) {
        setState(() {
          _cards!.remove(card);
          _notice = notice;
        });
      }
    } on ApiException catch (e) {
      if (mounted) setState(() => _notice = (BannerKind.error, errorMessage(l10n, e)));
    } finally {
      if (mounted) setState(() => _busyId = null);
    }
  }

  Future<void> _openFilters() async {
    final saved = await Navigator.of(context).push<bool>(MaterialPageRoute(fullscreenDialog: true, builder: (_) => const FiltersScreen()));
    if (saved == true && mounted) {
      setState(() => _notice = null);
      _load();
    }
  }

  Future<void> _openCard(Map<String, dynamic> card) async {
    final action = await Navigator.of(context).push<_Action>(MaterialPageRoute(builder: (_) => FullCardScreen(card: card)));
    if (action == null || !mounted) return;
    if (action == _Action.report) {
      setState(() => _cards!.remove(card)); // the report was sent from the full card
    } else {
      await _act(card, action);
    }
  }

  String? _summary(AppLocalizations l10n, AppState state) {
    final f = _filter;
    if (f == null) return null;
    final city = state.cities.where((c) => c['code'] == f['city']).map((c) => c['name'] as String).firstOrNull ?? f['city'] as String;
    return l10n.filterSummary(city, f['radiusKm'] as int, f['ageMin'] as int, f['ageMax'] as int);
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    final paused = state.me?.status == 'paused';
    final summary = _summary(l10n, state);
    final e = _error;

    final List<Widget> content;
    if (_needsBadge) {
      content = [
        EmptyState(
          key: const Key('needs-badge'),
          icon: Icons.verified_user_outlined,
          title: l10n.needsBadgeTitle,
          body: l10n.todayNeedsVerification,
          actionLabel: (state.me?.verificationStatus ?? 'not_started') == 'not_started' ? l10n.verifyStartButton : l10n.verifyContinueButton,
          onAction: () async {
            state.verification = null;
            await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const VerificationFlow()));
            if (mounted) _load();
          },
        ),
      ];
    } else if (e != null) {
      content = [ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)];
    } else if (_cards == null) {
      content = const [LoadingSkeleton(shape: SkeletonShape.card, rows: 1)];
    } else if (paused) {
      content = [EmptyState(key: const Key('today-paused'), icon: Icons.pause_circle_outline, title: l10n.pausedTitle, body: l10n.pausedBody)];
    } else if (_cards!.isEmpty) {
      content = [
        EmptyState(
          key: const Key('today-empty'),
          icon: Icons.explore_outlined,
          title: l10n.todayEmptyTitle,
          body: l10n.todayEmpty,
          actionLabel: l10n.changeFiltersButton,
          onAction: _openFilters,
        ),
      ];
    } else {
      content = [
        for (final card in List.of(_cards!)) ...[
          _SuggestionCard(
            card: card,
            busy: _busyId == card['memberId'],
            onAction: (a) => _act(card, a),
            onOpen: () => _openCard(card),
          ),
          const SizedBox(height: AppSpace.xl),
        ],
      ];
    }

    return StepPage(
      title: l10n.todayTitle,
      body: l10n.suggestionsBody,
      topActions: const [UpdatesButton(), LanguageButton()],
      wrapActions: true,
      children: [
        if (summary != null && !_needsBadge) ...[
          Text(summary, key: const Key('filter-summary'), style: text.bodyLarge!.copyWith(color: AppColors.inkMuted)),
          const SizedBox(height: AppSpace.s),
        ],
        if (!_needsBadge)
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: SecondaryButton(key: const Key('open-filters'), label: l10n.filtersButton, icon: Icons.tune, onPressed: _openFilters),
          ),
        const SizedBox(height: AppSpace.xl),
        if (_notice != null) ...[
          Semantics(liveRegion: true, child: AppBanner(key: const Key('today-notice'), kind: _notice!.$1, message: _notice!.$2)),
          const SizedBox(height: AppSpace.xl),
        ],
        ...content,
      ],
    );
  }
}

/// The card's people facts, shared by the list and the full card.
ProfileCard _profileCard(Map<String, dynamic> card, {Key? key, List<Widget> actions = const [], VoidCallback? onTap}) => ProfileCard(
      key: key,
      name: card['firstName'] as String? ?? '',
      age: card['age'] as int? ?? 0,
      city: card['city'] as String? ?? '',
      reveal: PhotoReveal.hidden, // suggestions are at step 0: photos open only when both agree
      photoAspectRatio: 16 / 9,
      verified: card['verified'] as bool? ?? false,
      activeDaysAgo: daysSince(card['lastActiveAt'] as String?),
      replyRate: card['replyRatePercent'] as int?,
      oneLine: oneLineOf(card),
      onTap: onTap,
      actions: actions,
    );

/// "Not now", with what it does written under it (checkpoint 1, decision 8).
class _NotNow extends StatelessWidget {
  const _NotNow({required this.buttonKey, required this.name, required this.onPressed});

  final Key buttonKey;
  final String name;
  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        SecondaryButton(key: buttonKey, label: l10n.passButton, onPressed: onPressed),
        const SizedBox(height: AppSpace.xs),
        Text(l10n.passHint(name), style: Theme.of(context).textTheme.bodyMedium!.copyWith(color: AppColors.inkMuted)),
      ],
    );
  }
}

class _SuggestionCard extends StatelessWidget {
  const _SuggestionCard({required this.card, required this.busy, required this.onAction, required this.onOpen});

  final Map<String, dynamic> card;
  final bool busy;
  final ValueChanged<_Action> onAction;
  final VoidCallback onOpen;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final id = card['memberId'] as String;
    return _profileCard(
      card,
      key: Key('card-$id'),
      onTap: onOpen,
      actions: [
        PrimaryButton(key: Key('like-$id'), label: l10n.likeButton, busy: busy, onPressed: () => onAction(_Action.like)),
        _NotNow(buttonKey: Key('pass-$id'), name: card['firstName'] as String? ?? '', onPressed: busy ? null : () => onAction(_Action.pass)),
        Wrap(
          alignment: WrapAlignment.spaceBetween,
          spacing: AppSpace.s,
          children: [
            TextAction(key: Key('view-$id'), label: l10n.seeFullCard, icon: Icons.article_outlined, onPressed: onOpen),
            TextAction(key: Key('report-$id'), label: l10n.reportButton, icon: Icons.flag_outlined, onPressed: busy ? null : () => onAction(_Action.report)),
          ],
        ),
      ],
    );
  }
}

/// D2: everything a suggested person shares at step 0, each answer with its question. The action is carried out
/// back on Suggestions, so the list and its banner update in one place.
class FullCardScreen extends StatelessWidget {
  const FullCardScreen({super.key, required this.card});

  final Map<String, dynamic> card;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final nav = Navigator.of(context);
    final name = card['firstName'] as String? ?? '';
    return StepPage(
      title: name,
      onBack: () => nav.maybePop(),
      topActions: const [LanguageButton()],
      children: [
        _profileCard(card, key: const Key('detail-card')),
        const SizedBox(height: AppSpace.l),
        for (final f in answerFields(card)) FieldRow(label: label(l10n, 'q_${f['field']}'), value: fieldText(l10n, f)),
        const SizedBox(height: AppSpace.m),
        IconLine(icon: Icons.lock_outline, text: l10n.fullCardLater),
        // After the answers rather than pinned: read first, then decide; pinned, they took half the screen at 200%.
        PrimaryButton(key: const Key('detail-like'), label: l10n.likeButton, onPressed: () => nav.pop(_Action.like)),
        const SizedBox(height: AppSpace.m),
        _NotNow(buttonKey: const Key('detail-pass'), name: name, onPressed: () => nav.pop(_Action.pass)),
        const SizedBox(height: AppSpace.s),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextAction(
            key: const Key('detail-report'),
            label: l10n.reportButton,
            icon: Icons.flag_outlined,
            onPressed: () async {
              if (await showReportSheet(context, memberId: card['memberId'] as String)) nav.pop(_Action.report);
            },
          ),
        ),
      ],
    );
  }
}

enum _CountState { counting, ready, unavailable }

/// D3: strict filters (FR-30) with a live count of who fits (checkpoint 1, decision 3). Full height: at 200% text a
/// short sheet would scroll inside a scroll, and one screen is one task.
class FiltersScreen extends StatefulWidget {
  const FiltersScreen({super.key});

  @override
  State<FiltersScreen> createState() => _FiltersScreenState();
}

class _FiltersScreenState extends State<FiltersScreen> {
  static const _radii = [25, 50, 100, 200];
  static const _children = ['any', 'no_children', 'has_children'];
  static const _debounce = Duration(milliseconds: 400);

  final _community = TextEditingController();
  String _lastCommunity = '';
  String? _city;
  int _radius = 50;
  int _ageMin = 30;
  int _ageMax = 50;
  Set<String> _languages = {};
  String _childrenChoice = 'any';
  bool _loaded = false;
  Object? _loadError;
  Object? _saveError;
  bool _busy = false;

  int? _count;
  _CountState _countState = _CountState.counting;
  int _countSeq = 0;
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    _community.addListener(() {
      if (_community.text != _lastCommunity) {
        _lastCommunity = _community.text;
        _changed();
      }
    });
    _load();
  }

  @override
  void dispose() {
    _timer?.cancel();
    _community.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final state = AppScope.read(context);
    setState(() => _loadError = null);
    try {
      final results = await Future.wait([state.filters(), state.loadCities()]);
      final f = results[0] as Map<String, dynamic>;
      if (!mounted) return;
      setState(() {
        _city = f['city'] as String;
        _radius = f['radiusKm'] as int;
        _ageMin = f['ageMin'] as int;
        _ageMax = f['ageMax'] as int;
        _languages = ((f['languages'] as List<dynamic>?) ?? const []).cast<String>().toSet();
        _childrenChoice = f['children'] as String? ?? 'any';
        _lastCommunity = f['community'] as String? ?? '';
        _community.text = _lastCommunity;
        _loaded = true;
      });
      _fetchCount();
    } on ApiException catch (e) {
      if (mounted) setState(() => _loadError = e);
    }
  }

  Map<String, Object?> get _values => {
        'city': _city,
        'radiusKm': _radius,
        'ageMin': _ageMin,
        'ageMax': _ageMax,
        'languages': [for (final code in languageNames.keys) if (_languages.contains(code)) code],
        'children': _childrenChoice,
        'community': _community.text.trim().isEmpty ? null : _community.text.trim(),
      };

  /// Every change asks for a new count after a short pause; only the newest answer is shown.
  void _changed() {
    if (!_loaded) return;
    _timer?.cancel();
    setState(() => _countState = _CountState.counting);
    _timer = Timer(_debounce, _fetchCount);
  }

  void _set(VoidCallback change) {
    setState(change);
    _changed();
  }

  Future<void> _fetchCount() async {
    final seq = ++_countSeq;
    setState(() => _countState = _CountState.counting);
    try {
      final n = await AppScope.read(context).previewFilters(_values);
      if (mounted && seq == _countSeq) {
        setState(() {
          _count = n;
          _countState = _CountState.ready;
        });
      }
    } on ApiException {
      if (mounted && seq == _countSeq) setState(() => _countState = _CountState.unavailable); // offline or rate-limited
    }
  }

  Future<void> _save() async {
    setState(() {
      _busy = true;
      _saveError = null;
    });
    final nav = Navigator.of(context);
    try {
      await AppScope.read(context).saveFilters(_values);
      nav.pop(true);
    } on ApiException catch (e) {
      if (mounted) setState(() => _saveError = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final text = Theme.of(context).textTheme;
    Widget heading(String s) => Padding(
          padding: const EdgeInsets.only(top: AppSpace.xl, bottom: AppSpace.s),
          child: Text(s, style: text.titleMedium),
        );

    final countText = switch (_countState) {
      _CountState.counting => l10n.filterCounting,
      _CountState.unavailable => l10n.filterCountUnavailable,
      _CountState.ready => l10n.filterCount(_count ?? 0),
    };

    return StepPage(
      title: l10n.filtersTitle,
      body: l10n.filtersStateNote,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      primary: !_loaded
          ? null
          : Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Semantics(
                  liveRegion: true,
                  child: Text(
                    countText,
                    key: const Key('filter-count'),
                    style: text.bodyLarge!.copyWith(
                      fontWeight: AppType.strong,
                      color: _countState == _CountState.ready && _count == 0 ? AppColors.onAccentContainer : null,
                    ),
                  ),
                ),
                const SizedBox(height: AppSpace.m),
                PrimaryButton(key: const Key('save-filters'), label: l10n.saveButton, busy: _busy, onPressed: _save),
              ],
            ),
      children: [
        if (_loadError != null)
          ErrorState(message: errorMessage(l10n, _loadError!), offline: _loadError is ApiException && (_loadError as ApiException).isNetwork, onRetry: _load)
        else if (!_loaded)
          const LoadingSkeleton(rows: 4)
        else ...[
          PickerField(
            fieldKey: const Key('filter-city'),
            label: l10n.cityLabel,
            options: [for (final c in state.cities) (c['code'] as String, c['name'] as String)],
            value: _city,
            onChanged: (v) => _set(() => _city = v),
          ),
          heading(l10n.radiusLabel),
          OptionList(
            keyPrefix: 'radius-',
            options: [for (final km in _radii) ('$km', l10n.radiusKm(km))],
            selected: {'$_radius'},
            onChanged: (v) => _set(() => _radius = int.parse(v)),
          ),
          heading(l10n.ageBandLabel(_ageMin, _ageMax)),
          NumberStepper(
            key: const Key('age-min'),
            label: l10n.ageFromLabel,
            value: _ageMin,
            min: 18,
            max: _ageMax,
            lessLabel: l10n.stepperLess(l10n.ageFromLabel),
            moreLabel: l10n.stepperMore(l10n.ageFromLabel),
            onChanged: (v) => _set(() => _ageMin = v),
          ),
          const SizedBox(height: AppSpace.l),
          NumberStepper(
            key: const Key('age-max'),
            label: l10n.ageToLabel,
            value: _ageMax,
            min: _ageMin,
            max: 80,
            lessLabel: l10n.stepperLess(l10n.ageToLabel),
            moreLabel: l10n.stepperMore(l10n.ageToLabel),
            onChanged: (v) => _set(() => _ageMax = v),
          ),
          heading(l10n.languagesFilterLabel),
          Text(l10n.languagesFilterHelper, style: text.bodyMedium!.copyWith(color: AppColors.inkMuted)),
          const SizedBox(height: AppSpace.s),
          OptionList(
            keyPrefix: 'filter-lang-',
            multiple: true,
            options: [for (final e in languageNames.entries) (e.key, e.value)],
            selected: _languages,
            onChanged: (code) => _set(() => _languages.contains(code) ? _languages.remove(code) : _languages.add(code)),
          ),
          heading(l10n.childrenFilterLabel),
          OptionList(
            keyPrefix: 'children-',
            options: [for (final c in _children) (c, label(l10n, 'children_$c'))],
            selected: {_childrenChoice},
            onChanged: (v) => _set(() => _childrenChoice = v),
          ),
          const SizedBox(height: AppSpace.xl),
          InputField(
            fieldKey: const Key('filter-community'),
            controller: _community,
            label: l10n.communityFilterLabel,
            helper: l10n.communityFilterHelper,
          ),
          if (_saveError != null) ...[
            const SizedBox(height: AppSpace.l),
            Semantics(liveRegion: true, child: AppBanner(key: const Key('error'), kind: BannerKind.error, message: errorMessage(l10n, _saveError!))),
          ],
        ],
      ],
    );
  }
}
