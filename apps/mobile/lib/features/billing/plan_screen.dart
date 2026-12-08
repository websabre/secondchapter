import 'package:intl/intl.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../app_version.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/app_store.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../messaging/messaging_screens.dart';

// Slice I (docs/ui/screens/I-plus.md). FR-80: price, what unlocks and how many live matching profiles exist, all before
// payment. Stopping renewal is one tap. Chat with matches is listed as always free. Paying goes through the payment
// component (PaymentLauncher: Razorpay today, decision 2).
//
// On iPhone (slice iOS-3, owner decision 2026-12-06) Plus is bought only through Apple: Apple's own price for each
// product, Restore purchases, and Stop renewal opens Apple's subscription settings. The iPhone terms follow
// docs/billing/plan-terms.md, "On iPhone". Razorpay is never offered on iPhone.

enum _Note { paid, cancelled, pending, stopped, error }

/// I1–I4: the plan screen.
class PlanScreen extends StatefulWidget {
  const PlanScreen({super.key});

  @override
  State<PlanScreen> createState() => _PlanScreenState();
}

class _PlanScreenState extends State<PlanScreen> {
  Map<String, dynamic>? _screen;
  Object? _loadError;
  String? _chosen;
  (_Note, String)? _note;
  bool _busy = false;
  final _noteKey = GlobalKey();

  /// Buying through Apple: true on iPhone.
  late final bool _apple = AppScope.read(context).appStore != null;

  /// Apple's price for each App Store product it knows, as Apple formats it. A plan without one is not offered.
  Map<String, String> _applePrices = const {};

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loadError = null);
    try {
      final state = AppScope.read(context);
      final s = await state.plans();
      final prices = _apple
          ? await state.appStore!.prices({
              for (final p in ((s['plans'] as List?) ?? const []).cast<Map<String, dynamic>>())
                if (p['appleProductId'] case final String id) id,
            })
          : const <String, String>{};
      if (mounted) {
        setState(() {
          _screen = s;
          _applePrices = prices;
        });
      }
    } on ApiException catch (e) {
      if (mounted) setState(() => _loadError = e);
    }
  }

  static String _rupees(num paise) => '₹${(paise / 100).toStringAsFixed(paise % 100 == 0 ? 0 : 2)}';

  String _feature(AppLocalizations l10n, String code) {
    final daily = RegExp(r'^daily_suggestions_(\d+)$').firstMatch(code);
    return daily != null ? l10n.planDailySuggestions(int.parse(daily.group(1)!)) : label(l10n, 'pf_$code');
  }

  String _date(String iso) => DateFormat.yMMMd(AppScope.read(context).languageCode).format(DateTime.parse(iso).toLocal());

  /// The last 7 days count down (owner decision I-Q2); the pilot-ending notice opens this screen.
  String _pilotTitle(AppLocalizations l10n, String? ends) {
    if (ends == null) return l10n.planFreeTitle;
    final days = _daysLeft(ends);
    return days == null ? l10n.planFreeUntilTitle(_date(ends)) : l10n.planFreeEndingTitle(days, _date(ends));
  }

  /// Whole calendar days until the pilot ends, when that is 7 or fewer; otherwise null.
  int? _daysLeft(String iso) {
    final end = DateTime.parse(iso).toLocal();
    final now = DateTime.now();
    final days = DateTime(end.year, end.month, end.day).difference(DateTime(now.year, now.month, now.day)).inDays;
    return days >= 0 && days <= 7 ? days : null;
  }

  List<Map<String, dynamic>> get _plans => ((_screen?['plans'] as List?) ?? const []).cast<Map<String, dynamic>>();

  /// The plans that can be bought here: on iPhone, only those Apple has a price for.
  List<Map<String, dynamic>> get _sellable => _apple ? _plans.where((p) => _applePrices.containsKey(p['appleProductId'])).toList() : _plans;

  /// The price charged here: Apple's on iPhone, ours (GST included) elsewhere.
  String _price(Map<String, dynamic> plan) =>
      _apple && _applePrices[plan['appleProductId']] != null ? _applePrices[plan['appleProductId']]! : _rupees(plan['pricePaise'] as num);

  String _priceOf(String code) {
    final plan = _plans.where((p) => p['code'] == code).firstOrNull;
    return plan == null ? _rupees(0) : _price(plan);
  }

  Future<void> _run(Future<(_Note, String)?> Function() action) async {
    setState(() {
      _busy = true;
      _note = null;
    });
    final l10n = AppLocalizations.of(context);
    try {
      final note = await action();
      if (mounted) setState(() => _note = note);
    } catch (e) {
      if (mounted) setState(() => _note = (_Note.error, errorMessage(l10n, e)));
    } finally {
      if (mounted) setState(() => _busy = false);
      _showNote();
    }
  }

  /// The result banner is at the top, and Pay or Stop renewal is further down: scroll back so the result is seen.
  void _showNote() => WidgetsBinding.instance.addPostFrameCallback((_) {
        final c = _noteKey.currentContext;
        final position = c == null ? null : Scrollable.maybeOf(c)?.position;
        if (c == null || position == null) return;
        if (MediaQuery.disableAnimationsOf(c)) {
          position.jumpTo(position.minScrollExtent);
        } else {
          position.animateTo(position.minScrollExtent, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
        }
      });

  Future<void> _buy(Map<String, dynamic> plan) => _run(() async {
        final l10n = AppLocalizations.of(context);
        final state = AppScope.read(context);
        final terms = _screen!['termsVersion'] as int? ?? 1;
        try {
          final after = _apple
              ? await state.buyFromApple(plan['appleProductId'] as String, termsVersion: terms)
              : await state.buy(plan['code'] as String, label(l10n, 'plan_${plan['code']}'), termsVersion: terms);
          if (after == null) return (_Note.cancelled, l10n.planPaymentCancelled);
          setState(() {
            _screen = after;
            _chosen = null;
          });
          return (_Note.paid, l10n.planPaid);
        } on ApiException catch (e) {
          // Terms or prices changed while this screen was open: show the new ones before anyone pays.
          if (e.code == 'purchase_pending') return (_Note.pending, l10n.planPending);
          if (e.code == 'terms_changed' || e.code == 'plus_free_now') await _load();
          rethrow;
        }
      });

  /// Apple requires a way to restore purchases: it sends the Apple ID's current subscription to the server.
  Future<void> _restore() => _run(() async {
        final l10n = AppLocalizations.of(context);
        final after = await AppScope.read(context).restoreApplePurchases(termsVersion: _screen!['termsVersion'] as int? ?? 1);
        if (after == null) return (_Note.cancelled, l10n.planNothingToRestore);
        setState(() => _screen = after);
        return (_Note.paid, l10n.planRestored);
      });

  /// Stopping an Apple plan happens in Apple's settings; Apple then tells the server. Reload when the member is back.
  Future<void> _manageApple() => _run(() async {
        final state = AppScope.read(context);
        await state.manageAppleSubscription();
        final after = await state.plans();
        if (mounted) setState(() => _screen = after);
        return null;
      });

  Future<void> _cancel() => _run(() async {
        final l10n = AppLocalizations.of(context);
        final after = await AppScope.read(context).cancelPlan();
        setState(() => _screen = after);
        return (_Note.stopped, l10n.planCancelled(_date((after['current'] as Map<String, dynamic>)['endsAt'] as String)));
      });

  Widget _checks(List<String> codes, AppLocalizations l10n) =>
      Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [for (final c in codes) IconLine(icon: Icons.check, text: _feature(l10n, c))]);

  /// The count before paying, or why there is none (FR-80).
  Widget _count(AppLocalizations l10n, Map<String, dynamic> s) {
    final verified = AppScope.of(context).me?.clearToMatch ?? false;
    if (!verified) {
      return AppBanner(key: const Key('plan-unverified'), kind: BannerKind.warning, title: l10n.verifyCardTitle, message: l10n.planUnverifiedBody);
    }
    final n = s['liveMatchingProfiles'] as int? ?? 0;
    return AppBanner(key: const Key('plan-live-count'), kind: n == 0 ? BannerKind.warning : BannerKind.info, message: l10n.planLiveCount(n));
  }

  /// The reply guarantee in simple words, with the server's numbers. Shown only where Plus includes it.
  List<Widget> _promise(AppLocalizations l10n, Map<String, dynamic> s) {
    if (!_plans.any((p) => (p['unlocks'] as List).contains('reply_guarantee'))) return const [];
    return [
      SectionHeading(title: l10n.planPromiseTitle),
      Column(key: const Key('plan-promise'), crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        IconLine(icon: Icons.forum_outlined, text: l10n.planPromise1(s['replyGuaranteeMinContacts'] as int? ?? 3, s['replyGuaranteeDays'] as int? ?? 14)),
        IconLine(icon: Icons.replay, text: _apple ? l10n.planPromise2Apple : l10n.planPromise2),
        IconLine(icon: Icons.support_agent, text: l10n.planPromise3),
      ]),
    ];
  }

  /// The clauses, filled from the server's values so they always match the real price and rules.
  Widget _terms(AppLocalizations l10n, Map<String, dynamic> s) {
    final text = Theme.of(context).textTheme;
    final monthly = _sellable.where((p) => p['recurring'] == true).firstOrNull;
    final guarantee = _plans.any((p) => (p['unlocks'] as List).contains('reply_guarantee'));
    final minContacts = s['replyGuaranteeMinContacts'] as int? ?? 3;
    final days = s['replyGuaranteeDays'] as int? ?? 14;
    final lines = _apple
        ? [
            if (monthly != null) l10n.planTermRenewApple(_price(monthly)),
            if (monthly != null) l10n.planTermReminder(s['renewalReminderDays'] as int? ?? 3),
            l10n.planTermStopApple,
            l10n.planTermRefundApple,
            if (guarantee) l10n.planTermGuaranteeApple(minContacts, days),
            l10n.planTermErrorsApple,
            l10n.planTermDeleteApple,
          ]
        : [
      if (monthly != null) l10n.planTermRenew(_rupees(monthly['pricePaise'] as num)),
      if (monthly != null) l10n.planTermReminder(s['renewalReminderDays'] as int? ?? 3),
      l10n.planTermStop,
      l10n.planTermRenewalRefund,
      l10n.planTermNoPartial,
      if (guarantee) l10n.planTermGuarantee(minContacts, days),
      l10n.planTermErrors,
      l10n.planTermDelete,
    ];
    return Column(key: const Key('plan-terms'), crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      SectionHeading(title: l10n.planTermsTitle),
      for (final line in lines)
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpace.s),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            ExcludeSemantics(child: Text('•  ', style: text.bodyLarge)),
            Expanded(child: Text(line, style: text.bodyLarge)),
          ]),
        ),
    ]);
  }

  /// App Review guideline 3.1.2: a subscription offered through Apple links to the privacy policy and terms of use.
  Widget _legalLinks(AppLocalizations l10n) {
    final privacy = privacyPolicyUrl;
    return Wrap(key: const Key('plan-legal'), spacing: AppSpace.m, children: [
      if (privacy != null) TextAction(key: const Key('plan-privacy'), label: l10n.planPrivacyLink, onPressed: () => WebLinks.open(privacy)),
      TextAction(key: const Key('plan-terms-of-use'), label: l10n.planTermsOfUseLink, onPressed: () => WebLinks.open(Uri.parse(termsOfUseUrl))),
    ]);
  }

  Widget _current(AppLocalizations l10n, Map<String, dynamic> current) {
    final text = Theme.of(context).textTheme;
    final renews = current['autoRenew'] == true;
    final ends = _date(current['endsAt'] as String);
    // An Apple plan is stopped in Apple's settings: from this screen on iPhone, from the iPhone's Settings elsewhere.
    final byApple = current['store'] == 'app_store';
    return DecoratedBox(
      key: const Key('plan-current'),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.card),
        border: Border.all(color: AppColors.divider),
      ),
      child: Padding(
        padding: const EdgeInsets.all(AppSpace.l),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(l10n.planCurrent(label(l10n, 'plan_${current['planCode']}')), style: text.titleMedium),
          const SizedBox(height: AppSpace.xs),
          Text(
            current['nextRenewalAt'] is String && current['nextRenewalPaise'] is num
                ? l10n.planRenewsFor(_date(current['nextRenewalAt'] as String), _rupees(current['nextRenewalPaise'] as num))
                : renews
                    ? l10n.planRenews(ends)
                    : l10n.planEnds(ends),
            style: text.bodyLarge,
          ),
          if (renews && byApple && !_apple) ...[
            const SizedBox(height: AppSpace.m),
            Text(l10n.planPaidThroughApple, key: const Key('plan-paid-through-apple'), style: text.bodyLarge),
          ] else if (renews) ...[
            const SizedBox(height: AppSpace.m),
            SecondaryButton(key: const Key('plan-cancel'), label: l10n.planCancel, busy: _busy, onPressed: byApple ? _manageApple : _cancel),
            const SizedBox(height: AppSpace.xs),
            Text(byApple ? l10n.planStopHelpApple(ends) : l10n.planStopHelp(ends), style: text.bodyMedium!.copyWith(color: AppColors.inkMuted)),
          ],
        ]),
      ),
    );
  }

  List<Widget> _choose(AppLocalizations l10n, Map<String, dynamic> s) {
    final unlocks = (_plans.firstOrNull?['unlocks'] as List?)?.cast<String>() ?? const <String>[];
    return [
      SectionHeading(title: l10n.planWhatPlusAdds),
      _checks(unlocks, l10n),
      SectionHeading(title: l10n.planChooseTitle),
      for (final p in _sellable)
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpace.m),
          child: PlanCard(
            key: Key('plan-${p['code']}'),
            name: label(l10n, 'plan_${p['code']}'),
            price: _price(p),
            priceNote: _apple
                ? (p['recurring'] == true ? l10n.planAppleMonthNote : l10n.planAppleWeekNote(p['days'] as int))
                : (p['recurring'] == true ? l10n.planMonthNote : l10n.planWeekNote(p['days'] as int)),
            selected: _chosen == p['code'],
            onTap: _busy ? null : () => setState(() => _chosen = p['code'] as String),
          ),
        ),
      ..._promise(l10n, s),
      _terms(l10n, s),
      if (_apple) _legalLinks(l10n),
    ];
  }

  Widget? _payButton(AppLocalizations l10n) {
    final plan = _sellable.where((p) => p['code'] == _chosen).firstOrNull;
    if (plan == null) return null;
    final price = _price(plan);
    return PrimaryButton(
      key: Key('plan-buy-${plan['code']}'),
      label: plan['recurring'] == true ? l10n.planBuyRecurring(price) : l10n.planBuy(price),
      busy: _busy,
      onPressed: () => _buy(plan),
    );
  }

  Widget? _noteBanner() {
    final note = _note;
    if (note == null) return null;
    final kind = switch (note.$1) {
      _Note.paid || _Note.stopped => BannerKind.success,
      _Note.cancelled || _Note.pending => BannerKind.info,
      _Note.error => BannerKind.error,
    };
    return Semantics(key: _noteKey, liveRegion: true, child: AppBanner(key: const Key('plan-message'), kind: kind, message: note.$2));
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final s = _screen;
    final e = _loadError;
    final current = s?['current'] as Map<String, dynamic>?;
    final pilot = s?['freePlusForAll'] == true;
    final selling = s != null && current == null && !pilot && s['available'] == true && _sellable.isNotEmpty;
    final note = _noteBanner();
    final nav = Navigator.of(context);
    final pilotEnds = s?['pilotEndsAt'] as String?;
    return StepPage(
      title: l10n.plusTitle,
      body: l10n.plusBody,
      onBack: () => nav.maybePop(),
      topActions: const [LanguageButton()],
      primary: selling ? _payButton(l10n) : null,
      children: [
        if (s == null && e != null)
          ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load)
        else if (s == null)
          const LoadingSkeleton(rows: 4)
        else ...[
          if (note != null) ...[note, const SizedBox(height: AppSpace.m)],
          if (current != null) ...[
            _current(l10n, current),
            const SizedBox(height: AppSpace.m),
          ] else if (pilot) ...[
            AppBanner(
              key: const Key('plan-free'),
              kind: BannerKind.success,
              title: _pilotTitle(l10n, pilotEnds),
              message: l10n.planFreeBody(_priceOf('plus_month'), _priceOf('plus_week')),
            ),
            const SizedBox(height: AppSpace.m),
          ] else if (!selling) ...[
            AppBanner(key: const Key('plan-unavailable'), kind: BannerKind.info, message: l10n.planNotAvailable),
            const SizedBox(height: AppSpace.m),
          ],
          _count(l10n, s),
          if (pilot && current == null) ...[
            SectionHeading(title: l10n.planWhatYouHave),
            _checks((_plans.firstOrNull?['unlocks'] as List?)?.cast<String>() ?? const [], l10n),
            // Free Plus carries no reply guarantee (owner decision I-Q1); say where it comes from instead.
            if (s['replyGuaranteeOnPaidPlans'] == true) IconLine(key: const Key('plan-guarantee-paid'), icon: Icons.info_outline, text: l10n.planGuaranteePaidOnly),
          ],
          if (selling) ..._choose(l10n, s),
          if (_apple && current == null && !pilot)
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: TextAction(key: const Key('plan-restore'), label: l10n.planRestore, onPressed: _busy ? null : _restore),
            ),
          if (current != null) ...[
            ..._promise(l10n, s),
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: TextAction(
                key: const Key('plan-help'),
                label: l10n.planHelpButton,
                onPressed: () => nav.push(MaterialPageRoute<void>(builder: (_) => const SupportScreen())),
              ),
            ),
          ],
          SectionHeading(title: l10n.planAlwaysFree),
          _checks(((s['alwaysFree'] as List?) ?? const []).cast<String>(), l10n),
        ],
      ],
    );
  }
}
