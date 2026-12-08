import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/app_store.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../shared/when.dart';

// Slice K (docs/ui/screens/K-system-states.md): the app-wide states that take over the whole screen. Each has the
// language button, no Back (there is nowhere to go back to), and one main action. The heading and body are read
// aloud when the state appears.

/// K1 no internet, K2 not answering, K3 maintenance: Try again starts the app over.
class RetryStateScreen extends StatefulWidget {
  const RetryStateScreen({super.key, required this.kind});

  /// [Stage.offline], [Stage.unreachable] or [Stage.maintenance].
  final Stage kind;

  @override
  State<RetryStateScreen> createState() => _RetryStateScreenState();
}

class _RetryStateScreenState extends State<RetryStateScreen> {
  bool _busy = false;

  Future<void> _retry() async {
    setState(() => _busy = true);
    try {
      await AppScope.read(context).start();
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final until = AppScope.of(context).maintenanceUntil;
    final (icon, title, body) = switch (widget.kind) {
      Stage.offline => (Icons.wifi_off, l10n.offlineTitle, l10n.offlineBody),
      Stage.unreachable => (Icons.cloud_off_outlined, l10n.unreachableTitle, l10n.unreachableBody),
      _ => (Icons.build_outlined, l10n.maintenanceTitle, l10n.maintenanceBody),
    };
    return StepPage(
      key: Key('stage-${widget.kind == Stage.offline ? 'offline' : widget.kind == Stage.unreachable ? 'unreachable' : 'maintenance'}'),
      icon: icon,
      announce: true,
      title: title,
      body: body,
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('system-retry'), label: l10n.tryAgain, busy: _busy, onPressed: _retry),
      children: [
        if (widget.kind == Stage.maintenance && until != null)
          IconLine(key: const Key('maintenance-until'), icon: Icons.schedule, text: l10n.maintenanceUntil(dayAndTime(context, until))),
      ],
    );
  }
}

/// K4: this app is older than the service allows.
class UpdateRequiredScreen extends StatefulWidget {
  const UpdateRequiredScreen({super.key});

  @override
  State<UpdateRequiredScreen> createState() => _UpdateRequiredScreenState();
}

class _UpdateRequiredScreenState extends State<UpdateRequiredScreen> {
  bool _noStore = false;

  Future<void> _open() async {
    final opened = await AppStore.open();
    if (mounted) setState(() => _noStore = !opened);
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final iphone = Theme.of(context).platform == TargetPlatform.iOS;
    return StepPage(
      key: const Key('stage-update'),
      icon: Icons.system_update_outlined,
      announce: true,
      title: l10n.updateTitle,
      body: iphone ? l10n.updateBodyIos : l10n.updateBody,
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('update-open-store'), label: iphone ? l10n.updateButtonIos : l10n.updateButton, onPressed: _open),
      children: [
        if (_noStore)
          Semantics(
            liveRegion: true,
            child: AppBanner(key: const Key('update-store-fallback'), kind: BannerKind.info, message: iphone ? l10n.updateStoreFallbackIos : l10n.updateStoreFallback),
          ),
      ],
    );
  }
}

/// K5: the server refused the saved session. Says why, and that nothing is lost.
class SessionExpiredScreen extends StatelessWidget {
  const SessionExpiredScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return StepPage(
      key: const Key('stage-session-expired'),
      icon: Icons.lock_clock_outlined,
      announce: true,
      title: l10n.sessionExpiredTitle,
      body: l10n.sessionExpiredBody,
      topActions: const [LanguageButton()],
      primary: PrimaryButton(key: const Key('session-sign-in'), label: l10n.sessionSignIn, onPressed: AppScope.read(context).backToStart),
    );
  }
}
