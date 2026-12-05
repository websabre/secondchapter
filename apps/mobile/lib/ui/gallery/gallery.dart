import 'package:cupertino_ui/cupertino_ui.dart' show GlobalCupertinoLocalizations;
import 'package:flutter_localizations/flutter_localizations.dart' show GlobalWidgetsLocalizations;
import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../ui.dart';

// Developer tool, not part of the member app: lib/main_gallery.dart is its only entry point, so a release
// build of the app (lib/main.dart) can't reach it. Its own labels (component and state names) are English
// on purpose; every component inside renders in the chosen language. Names, places and prices are samples.

/// Sample content in both languages, so the gallery and the golden tests show real-length Telugu.
class GallerySample {
  const GallerySample(this.lang);

  final String lang;
  bool get te => lang == 'te';

  String get name => te ? 'లక్ష్మి' : 'Lakshmi';
  String get city => te ? 'విశాఖపట్నం' : 'Visakhapatnam';
  String get oneLine => te
      ? 'సముద్రం ఒడ్డున పొద్దున్నే నడక, ప్రశాంతంగా ఒక కప్పు టీ నాకు ఇష్టం.'
      : 'I love early walks by the sea and a quiet cup of tea.';
  String get theirMessage => te ? 'నమస్తే. మీ వారం ఎలా గడిచింది?' : 'Namaste. How was your week?';
  String get myMessage => te
      ? 'బాగుంది, ధన్యవాదాలు. హైదరాబాద్‌లో మా అమ్మాయిని చూసి వచ్చాను.'
      : 'Good, thank you. I visited my daughter in Hyderabad.';
  String get time => te ? 'ఉ. 10:42' : '10:42 am';

  // Sample prices only: real prices are an open question (docs/open-questions.md).
  String get monthPrice => '₹499';
  String get weekPrice => '₹149';
}

typedef GalleryBuilder = Widget Function(BuildContext context, GallerySample sample);

/// One component and its states. The golden tests render exactly these.
class GalleryEntry {
  const GalleryEntry(this.id, this.title, this.build);

  final String id;
  final String title;
  final GalleryBuilder build;
}

void _noop() {}

/// A labelled state inside an entry: the label is for the developer, the child is the component.
class GalleryState extends StatelessWidget {
  const GalleryState(this.label, this.child, {super.key});

  final String label;
  final Widget child;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: AppSpace.xl),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            ExcludeSemantics(
              child: Text(label.toUpperCase(),
                  style: Theme.of(context).textTheme.labelMedium!.copyWith(color: AppColors.inkMuted, fontFamily: AppType.family)),
            ),
            const SizedBox(height: AppSpace.s),
            child,
          ],
        ),
      );
}

Widget _states(List<GalleryState> states) =>
    Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: states);

final List<GalleryEntry> galleryEntries = [
  GalleryEntry('primary-button', 'PrimaryButton', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState('default', PrimaryButton(label: l10n.sendCodeButton, onPressed: _noop)),
      GalleryState('with icon', PrimaryButton(label: l10n.likeButton, icon: Icons.favorite_border, onPressed: _noop)),
      GalleryState('busy', PrimaryButton(label: l10n.sendCodeButton, busy: true, onPressed: _noop)),
      GalleryState('disabled', PrimaryButton(label: l10n.sendCodeButton, onPressed: null)),
    ]);
  }),
  GalleryEntry('secondary-button', 'SecondaryButton', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState('default', SecondaryButton(label: l10n.passButton, onPressed: _noop)),
      GalleryState('with icon', SecondaryButton(label: l10n.choosePhotoButton, icon: Icons.photo_library_outlined, onPressed: _noop)),
      GalleryState('disabled', SecondaryButton(label: l10n.passButton, onPressed: null)),
    ]);
  }),
  GalleryEntry('text-action', 'TextAction', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState('default', Align(alignment: AlignmentDirectional.centerStart, child: TextAction(label: l10n.changeNumberButton, onPressed: _noop))),
      GalleryState('with icon', Align(alignment: AlignmentDirectional.centerStart, child: TextAction(label: l10n.reportButton, icon: Icons.flag_outlined, onPressed: _noop))),
      GalleryState('destructive', Align(alignment: AlignmentDirectional.centerStart, child: TextAction(label: l10n.blockButton, icon: Icons.block, destructive: true, onPressed: _noop))),
    ]);
  }),
  GalleryEntry('input-field', 'InputField', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState('empty with helper', InputField(label: l10n.phoneLabel, helper: l10n.phoneHint, keyboardType: TextInputType.phone)),
      GalleryState('filled', InputField(label: l10n.nameLabel, controller: TextEditingController(text: s.name))),
      GalleryState('error', InputField(label: l10n.phoneLabel, helper: l10n.phoneHint, error: l10n.errorInvalidPhone, controller: TextEditingController(text: '98765'))),
    ]);
  }),
  GalleryEntry('otp-field', 'OtpField', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState('empty', OtpField(label: l10n.otpLabel, controller: TextEditingController())),
      GalleryState('partly typed', OtpField(label: l10n.otpLabel, controller: TextEditingController(text: '4821'))),
      GalleryState('error', OtpField(label: l10n.otpLabel, controller: TextEditingController(text: '482193'), error: l10n.errorCodeInvalid(3))),
    ]);
  }),
  GalleryEntry('profile-card', 'ProfileCard', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState(
        'suggestion (photo blurred) with actions',
        ProfileCard(
          name: s.name,
          age: 46,
          city: s.city,
          reveal: PhotoReveal.blurred,
          activeDaysAgo: 0,
          replyRate: 80,
          oneLine: s.oneLine,
          onTap: _noop,
          actions: [
            PrimaryButton(label: l10n.likeButton, onPressed: _noop),
            SecondaryButton(label: l10n.passButton, onPressed: _noop),
          ],
        ),
      ),
      GalleryState(
        'match (photo clear), new member',
        ProfileCard(name: s.name, age: 46, city: s.city, reveal: PhotoReveal.clear, activeDaysAgo: 3, replyRate: null),
      ),
    ]);
  }),
  GalleryEntry('photo-tile', 'PhotoTile', (context, s) => _states([
        GalleryState('hidden', PhotoTile(reveal: PhotoReveal.hidden, name: s.name, aspectRatio: 16 / 9)),
        GalleryState('blurred', PhotoTile(reveal: PhotoReveal.blurred, name: s.name, aspectRatio: 16 / 9)),
        GalleryState('clear', PhotoTile(reveal: PhotoReveal.clear, name: s.name, aspectRatio: 16 / 9)),
      ])),
  GalleryEntry('verified-badge', 'VerifiedBadge', (context, s) => _states([
        const GalleryState('default (tap for detail)', Align(alignment: AlignmentDirectional.centerStart, child: VerifiedBadge())),
        GalleryState(
          'detail sheet content',
          _SheetFrame(
            child: AppBottomSheet(
              title: AppLocalizations.of(context).badgeMaritalVerified,
              icon: Icons.verified_outlined,
              body: AppLocalizations.of(context).badgeMaritalVerifiedDetail,
            ),
          ),
        ),
      ])),
  GalleryEntry('active-badge', 'ActiveBadge', (context, s) => _states([
        const GalleryState('today', Align(alignment: AlignmentDirectional.centerStart, child: ActiveBadge(daysAgo: 0))),
        const GalleryState('3 days ago', Align(alignment: AlignmentDirectional.centerStart, child: ActiveBadge(daysAgo: 3))),
      ])),
  GalleryEntry('reply-rate-chip', 'ReplyRateChip', (context, s) => _states([
        const GalleryState('80%', Align(alignment: AlignmentDirectional.centerStart, child: ReplyRateChip(percent: 80))),
        const GalleryState('new member', Align(alignment: AlignmentDirectional.centerStart, child: ReplyRateChip(percent: null))),
      ])),
  GalleryEntry('rung-indicator', 'RungIndicator', (context, s) => _states([
        const GalleryState('nothing shared', RungIndicator(current: 0)),
        const GalleryState('clear photo shared', RungIndicator(current: 2)),
        const GalleryState('everything shared', RungIndicator(current: 4)),
      ])),
  GalleryEntry('status-pill', 'StatusPill', (context, s) => _states([
        GalleryState(
          'every status',
          Wrap(
            spacing: AppSpace.s,
            runSpacing: AppSpace.s,
            children: [for (final st in RequestStatus.values) StatusPill(status: st)],
          ),
        ),
      ])),
  GalleryEntry('chat-bubble', 'ChatBubble', (context, s) => _states([
        GalleryState('theirs', ChatBubble(text: s.theirMessage, mine: false, time: s.time)),
        GalleryState('mine, seen', ChatBubble(text: s.myMessage, mine: true, time: s.time, delivery: Delivery.seen)),
        GalleryState('mine, sending', ChatBubble(text: s.myMessage, mine: true, time: s.time, delivery: Delivery.sending)),
        GalleryState('mine, not sent (offline)', ChatBubble(text: s.myMessage, mine: true, time: s.time, delivery: Delivery.failed, onRetry: _noop)),
      ])),
  GalleryEntry('empty-state', 'EmptyState', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState(
        'no suggestions today',
        EmptyState(icon: Icons.explore_outlined, title: l10n.notificationsEmpty, body: l10n.todayEmpty, actionLabel: l10n.filtersButton, onAction: _noop),
      ),
    ]);
  }),
  GalleryEntry('error-state', 'ErrorState', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState('offline', ErrorState(message: l10n.errorNetwork, offline: true, onRetry: _noop)),
      GalleryState('other failure', ErrorState(message: l10n.errorGeneric, onRetry: _noop)),
    ]);
  }),
  GalleryEntry('loading-skeleton', 'LoadingSkeleton', (context, s) => _states(const [
        GalleryState('card', LoadingSkeleton(shape: SkeletonShape.card)),
        GalleryState('list', LoadingSkeleton(shape: SkeletonShape.list, rows: 2)),
      ])),
  GalleryEntry('banner', 'AppBanner', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState('info', AppBanner(kind: BannerKind.info, message: l10n.filtersStateNote)),
      GalleryState('warning', AppBanner(kind: BannerKind.warning, message: l10n.beCareful, actionLabel: l10n.reportButton, onAction: _noop)),
      GalleryState(
        'info with title and dismiss',
        AppBanner(
          kind: BannerKind.info,
          title: l10n.planFreeTitle,
          message: l10n.planFreeBody(s.monthPrice, s.weekPrice),
          onDismiss: _noop,
          dismissLabel: l10n.closeButton,
        ),
      ),
      GalleryState('success', AppBanner(kind: BannerKind.success, message: l10n.planPaid)),
    ]);
  }),
  GalleryEntry('bottom-sheet', 'AppBottomSheet', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState(
        'title, body and actions',
        _SheetFrame(
          child: AppBottomSheet(
            title: l10n.reportTitle,
            icon: Icons.flag_outlined,
            body: l10n.reportSent,
            actions: [
              PrimaryButton(label: l10n.reportSend, onPressed: _noop),
              SecondaryButton(label: l10n.cancelButton, onPressed: _noop),
            ],
          ),
        ),
      ),
    ]);
  }),
  GalleryEntry('confirm-dialog', 'ConfirmDialog', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState(
        'destructive, plain-words consequences',
        ConfirmDialog(
          title: l10n.deleteConfirmTitle,
          consequences: [l10n.deleteConfirmBody],
          confirmLabel: l10n.deleteConfirmYes,
          destructive: true,
        ),
      ),
    ]);
  }),
  GalleryEntry('plan-card', 'PlanCard', (context, s) {
    final l10n = AppLocalizations.of(context);
    return _states([
      GalleryState(
        'selected',
        PlanCard(
          name: l10n.plan_plus_month,
          price: s.monthPrice,
          priceNote: l10n.planRecurring(s.monthPrice),
          features: [l10n.pf_likes, l10n.pf_reveal_ladder, l10n.pf_reply_guarantee],
          selected: true,
          onTap: _noop,
        ),
      ),
      GalleryState(
        'not selected',
        PlanCard(name: l10n.plan_plus_week, price: s.weekPrice, priceNote: l10n.planOneOff(s.weekPrice, 7), selected: false, onTap: _noop),
      ),
    ]);
  }),
  GalleryEntry('language-switch', 'LanguageSwitch', (context, s) => _states([
        GalleryState('full (language choice, settings)', LanguageSwitch(current: s.lang, onChanged: (_) {})),
        GalleryState('compact (top bar)', Align(alignment: AlignmentDirectional.centerStart, child: LanguageSwitch(current: s.lang, compact: true, onChanged: (_) {}))),
      ])),
  GalleryEntry('stepper', 'StepProgress and NumberStepper', (context, s) {
    final l10n = AppLocalizations.of(context);
    final from = l10n.ageFromLabel;
    return _states([
      const GalleryState('step progress', StepProgress(current: 2, total: 5)),
      GalleryState(
        'number stepper',
        NumberStepper(label: from, value: 35, min: 18, max: 80, onChanged: (_) {}, lessLabel: l10n.stepperLess(from), moreLabel: l10n.stepperMore(from)),
      ),
      GalleryState(
        'number stepper at its maximum (plus disabled)',
        NumberStepper(label: from, value: 80, min: 18, max: 80, onChanged: (_) {}, lessLabel: l10n.stepperLess(from), moreLabel: l10n.stepperMore(from)),
      ),
    ]);
  }),
];

/// Draws a sheet as it looks when open (white, rounded top), inside the gallery page.
class _SheetFrame extends StatelessWidget {
  const _SheetFrame({required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context) => DecoratedBox(
        decoration: const BoxDecoration(
          color: AppColors.surface,
          borderRadius: BorderRadius.vertical(top: Radius.circular(AppRadius.sheet)),
          boxShadow: [BoxShadow(color: AppColors.scrim, blurRadius: 12)],
        ),
        child: Padding(padding: const EdgeInsets.only(top: AppSpace.xl), child: child),
      );
}

/// The gallery app: every component, in English or Telugu, at 100% or 200% text.
class GalleryApp extends StatefulWidget {
  const GalleryApp({super.key});

  @override
  State<GalleryApp> createState() => _GalleryAppState();
}

class _GalleryAppState extends State<GalleryApp> {
  String _lang = 'en';
  double _scale = 1;

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'Component gallery',
        debugShowCheckedModeBanner: false,
        theme: AppTheme.light(),
        locale: Locale(_lang),
        supportedLocales: const [Locale('en'), Locale('te')],
        localizationsDelegates: const [
          AppLocalizations.delegate,
          GlobalMaterialLocalizations.delegate,
          GlobalWidgetsLocalizations.delegate,
          GlobalCupertinoLocalizations.delegate,
        ],
        builder: (context, child) => MediaQuery(
          data: MediaQuery.of(context).copyWith(textScaler: TextScaler.linear(_scale)),
          child: child!,
        ),
        home: Builder(
          builder: (context) => Scaffold(
            appBar: AppBar(
              title: const Text('Component gallery'),
              actions: [
                TextButton(
                  key: const Key('gallery-language'),
                  onPressed: () => setState(() => _lang = _lang == 'en' ? 'te' : 'en'),
                  child: Text(_lang == 'en' ? 'తెలుగు' : 'English'),
                ),
                TextButton(
                  key: const Key('gallery-scale'),
                  onPressed: () => setState(() => _scale = _scale == 1 ? 2 : 1),
                  child: Text(_scale == 1 ? '200%' : '100%'),
                ),
              ],
            ),
            body: ListView.builder(
              padding: const EdgeInsets.symmetric(horizontal: AppSpace.screen, vertical: AppSpace.l),
              itemCount: galleryEntries.length,
              itemBuilder: (context, i) {
                final e = galleryEntries[i];
                return Padding(
                  padding: const EdgeInsets.only(bottom: AppSpace.xxl),
                  child: Column(
                    key: Key('gallery-${e.id}'),
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Semantics(header: true, child: Text(e.title, style: Theme.of(context).textTheme.titleMedium)),
                      const Divider(height: AppSpace.xl),
                      e.build(context, GallerySample(_lang)),
                    ],
                  ),
                );
              },
            ),
          ),
        ),
      );
}
