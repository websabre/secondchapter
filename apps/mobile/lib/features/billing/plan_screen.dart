import 'package:intl/intl.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../services/api_client.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';

/// FR-80: price, what unlocks and how many live matching profiles exist, all before payment.
/// Stopping renewal is one tap. Chat with matches is listed as always free.
class PlanScreen extends StatefulWidget {
  const PlanScreen({super.key});

  @override
  State<PlanScreen> createState() => _PlanScreenState();
}

class _PlanScreenState extends State<PlanScreen> {
  Map<String, dynamic>? _screen;
  String? _message;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final s = await AppScope.read(context).plans();
    if (mounted) setState(() => _screen = s);
  }

  static String _rupees(num paise) => '₹${(paise / 100).toStringAsFixed(paise % 100 == 0 ? 0 : 2)}';

  String _feature(AppLocalizations l10n, String code) {
    final daily = RegExp(r'^daily_suggestions_(\d+)$').firstMatch(code);
    return daily != null ? l10n.planDailySuggestions(int.parse(daily.group(1)!)) : label(l10n, 'pf_$code');
  }

  String _date(String iso) => DateFormat.yMMMd(AppScope.read(context).languageCode).format(DateTime.parse(iso).toLocal());

  Future<void> _run(Future<String?> Function() action) async {
    setState(() => _busy = true);
    final l10n = AppLocalizations.of(context);
    try {
      final message = await action();
      if (mounted) setState(() => _message = message);
    } catch (e) {
      if (mounted) setState(() => _message = errorMessage(l10n, e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _buy(Map<String, dynamic> plan) => _run(() async {
        final l10n = AppLocalizations.of(context);
        final state = AppScope.read(context);
        try {
          final after = await state.buy(plan['code'] as String, label(l10n, 'plan_${plan['code']}'),
              termsVersion: _screen!['termsVersion'] as int? ?? 1);
          if (after == null) return l10n.planPaymentCancelled;
          setState(() => _screen = after);
          return l10n.planPaid;
        } on ApiException catch (e) {
          // Terms or prices changed while this screen was open: show the new ones before anyone pays.
          if (e.code == 'terms_changed' || e.code == 'plus_free_now') await _load();
          rethrow;
        }
      });

  Future<void> _cancel() => _run(() async {
        final l10n = AppLocalizations.of(context);
        final after = await AppScope.read(context).cancelPlan();
        setState(() => _screen = after);
        return l10n.planCancelled(_date((after['current'] as Map<String, dynamic>)['endsAt'] as String));
      });

  /// The clauses, filled from the server's values so they always match the real price and rules.
  Widget _terms(AppLocalizations l10n, ThemeData theme, Map<String, dynamic> s) {
    final plans = (s['plans'] as List).cast<Map<String, dynamic>>();
    final monthly = plans.where((p) => p['recurring'] == true).firstOrNull;
    final lines = [
      if (monthly != null) l10n.planTermRenew(_rupees(monthly['pricePaise'] as num)),
      if (monthly != null) l10n.planTermReminder(s['renewalReminderDays'] as int? ?? 3),
      l10n.planTermStop,
      l10n.planTermRenewalRefund,
      l10n.planTermNoPartial,
      if (plans.any((p) => (p['unlocks'] as List).contains('reply_guarantee')))
        l10n.planTermGuarantee(s['replyGuaranteeMinContacts'] as int? ?? 3, s['replyGuaranteeDays'] as int? ?? 14),
      l10n.planTermErrors,
      l10n.planTermDelete,
    ];
    return Card(
      key: const Key('plan-terms'),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(l10n.planTermsTitle, style: theme.textTheme.titleLarge),
          for (final line in lines)
            Padding(
              padding: const EdgeInsets.only(top: 8),
              child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                const ExcludeSemantics(child: Text('•  ')),
                Expanded(child: Text(line)),
              ]),
            ),
        ]),
      ),
    );
  }

  Widget _freeCard(AppLocalizations l10n, ThemeData theme, Map<String, dynamic> s) {
    final plans = {for (final p in (s['plans'] as List).cast<Map<String, dynamic>>()) p['code'] as String: p};
    final unlocks = (plans.values.firstOrNull?['unlocks'] as List?)?.cast<String>() ?? const <String>[];
    return Card(
      key: const Key('plan-free'),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(l10n.planFreeTitle, style: theme.textTheme.titleLarge),
          const SizedBox(height: 8),
          Text(l10n.planFreeBody(_rupees(plans['plus_month']?['pricePaise'] as num? ?? 0), _rupees(plans['plus_week']?['pricePaise'] as num? ?? 0))),
          const SizedBox(height: 8),
          Text(l10n.planUnlocks, style: theme.textTheme.titleMedium),
          for (final u in unlocks)
            ListTile(contentPadding: EdgeInsets.zero, leading: const Icon(Icons.check_circle_outline, semanticLabel: ''), title: Text(_feature(l10n, u))),
        ]),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final s = _screen;
    final current = s?['current'] as Map<String, dynamic>?;
    return StepScaffold(
      title: l10n.planTitle,
      onBack: () => Navigator.of(context).maybePop(),
      children: [
        if (s == null)
          const Center(child: CircularProgressIndicator())
        else ...[
          if (_message != null)
            Padding(
              padding: const EdgeInsets.only(bottom: 16),
              child: Text(_message!, key: const Key('plan-message'), style: theme.textTheme.titleMedium),
            ),
          Text(l10n.planLiveCount(s['liveMatchingProfiles'] as int), key: const Key('plan-live-count'), style: theme.textTheme.titleLarge),
          const SizedBox(height: 16),
          if (current != null)
            Card(
              key: const Key('plan-current'),
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Text(l10n.planCurrent(label(l10n, 'plan_${current['planCode']}')), style: theme.textTheme.titleLarge),
                  const SizedBox(height: 8),
                  Text(current['nextRenewalAt'] is String
                      ? l10n.planRenewsFor(_date(current['nextRenewalAt'] as String), _rupees(current['nextRenewalPaise'] as num))
                      : current['autoRenew'] == true
                          ? l10n.planRenews(_date(current['endsAt'] as String))
                          : l10n.planEnds(_date(current['endsAt'] as String))),
                  if (current['autoRenew'] == true) ...[
                    const SizedBox(height: 12),
                    OutlinedButton(key: const Key('plan-cancel'), onPressed: _busy ? null : _cancel, child: Text(l10n.planCancel)),
                  ],
                ]),
              ),
            )
          else if (s['freePlusForAll'] == true)
            _freeCard(l10n, theme, s)
          else if (s['available'] != true)
            Text(l10n.planNotAvailable, key: const Key('plan-unavailable'))
          else ...[
            for (final p in (s['plans'] as List).cast<Map<String, dynamic>>())
              Card(
                key: Key('plan-${p['code']}'),
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    Text(label(l10n, 'plan_${p['code']}'), style: theme.textTheme.titleLarge),
                    const SizedBox(height: 4),
                    Text(p['recurring'] == true
                        ? l10n.planRecurring(_rupees(p['pricePaise'] as num))
                        : l10n.planOneOff(_rupees(p['pricePaise'] as num), p['days'] as int)),
                    const SizedBox(height: 8),
                    Text(l10n.planUnlocks, style: theme.textTheme.titleMedium),
                    for (final u in (p['unlocks'] as List).cast<String>())
                      ListTile(contentPadding: EdgeInsets.zero, leading: const Icon(Icons.add_circle_outline, semanticLabel: ''), title: Text(_feature(l10n, u))),
                    FilledButton(
                      key: Key('plan-buy-${p['code']}'),
                      onPressed: _busy ? null : () => _buy(p),
                      child: Text(p['recurring'] == true
                          ? l10n.planBuyRecurring(_rupees(p['pricePaise'] as num))
                          : l10n.planBuy(_rupees(p['pricePaise'] as num))),
                    ),
                  ]),
                ),
              ),
            _terms(l10n, theme, s),
          ],
          const Divider(height: 32),
          Text(l10n.planAlwaysFree, style: theme.textTheme.titleLarge),
          for (final f in (s['alwaysFree'] as List).cast<String>())
            ListTile(contentPadding: EdgeInsets.zero, leading: const Icon(Icons.check_circle_outline, semanticLabel: ''), title: Text(_feature(l10n, f))),
        ],
      ],
    );
  }
}
