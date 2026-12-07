import 'dart:convert';
import 'dart:io';

import 'package:intl/intl.dart';
import 'package:material_ui/material_ui.dart';
import 'package:path_provider/path_provider.dart';
import 'package:share_plus/share_plus.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../messaging/messaging_screens.dart';

// Slice H (docs/ui/screens/H-settings.md): notifications, language, a copy of your data, and deleting the account.

/// H2: where updates appear. No switches: there are no phone notifications yet, and a switch that controls nothing
/// would mislead (rule "no teaser notifications").
class NotificationSettingsScreen extends StatelessWidget {
  const NotificationSettingsScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final nav = Navigator.of(context);
    return StepPage(
      title: l10n.notificationsSettingsTitle,
      onBack: () => nav.maybePop(),
      topActions: const [LanguageButton()],
      primary: SecondaryButton(
        key: const Key('open-updates'),
        label: l10n.openUpdatesButton,
        icon: Icons.notifications_none,
        onPressed: () => nav.push(MaterialPageRoute<void>(builder: (_) => const NotificationsScreen())),
      ),
      children: [
        IconLine(icon: Icons.notifications_none, text: l10n.notificationsWhere),
        IconLine(icon: Icons.verified_outlined, text: l10n.notificationsWhat),
        IconLine(icon: Icons.schedule, text: l10n.notificationsLater),
      ],
    );
  }
}

/// H3: the two big language choices from first run.
class LanguageSettingsScreen extends StatelessWidget {
  const LanguageSettingsScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.of(context);
    return StepPage(
      title: l10n.languageTitle,
      body: l10n.languageBody,
      onBack: () => Navigator.of(context).maybePop(),
      children: [LanguageSwitch(current: state.languageCode, onChanged: state.switchLanguage)],
    );
  }
}

/// H5: a readable summary of the member's data (counts and dates), then an optional file to share (decision 5).
class ExportScreen extends StatefulWidget {
  const ExportScreen({super.key});

  /// Where the file is written: the app's private cache. Tests replace it.
  static Future<Directory> Function() tempDirectory = getTemporaryDirectory;

  /// Opens the system share sheet for one file. Tests replace it.
  static Future<void> Function(String path) shareFile = (path) async {
    await SharePlus.instance.share(ShareParams(files: [XFile(path, mimeType: 'application/json')]));
  };

  @override
  State<ExportScreen> createState() => _ExportScreenState();
}

class _ExportScreenState extends State<ExportScreen> {
  static const _fileName = 'second-chapter-data.json';
  Map<String, dynamic>? _data;
  bool _busy = false;
  Object? _error;
  File? _shareCopy;

  // share_plus copies a shared file into `<cache>/share_plus/` and keeps it until the next share. The receiving app
  // may still be reading it when the share sheet closes, so that copy is deleted when the member leaves this screen,
  // and on the next visit if the app was closed first.
  static File _shareCopyIn(Directory dir) => File('${dir.path}/share_plus/$_fileName');

  @override
  void initState() {
    super.initState();
    ExportScreen.tempDirectory().then((dir) => _delete(_shareCopyIn(dir)), onError: (_) {});
  }

  @override
  void dispose() {
    final copy = _shareCopy;
    if (copy != null) _delete(copy);
    super.dispose();
  }

  static void _delete(File f) {
    try {
      if (f.existsSync()) f.deleteSync();
    } on FileSystemException {
      // best effort: the cache is private to the app, and the next visit tries again
    }
  }

  Future<void> _load() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final data = await AppScope.read(context).exportData();
      if (mounted) setState(() => _data = data);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _share() async {
    final l10n = AppLocalizations.of(context);
    final data = _data;
    if (data == null) return;
    final ok = await showConfirmDialog(
      context,
      title: l10n.exportShareTitle,
      consequences: [l10n.exportShareWarning],
      confirmLabel: l10n.exportShareConfirm,
      cancelLabel: l10n.cancelButton,
      confirmKey: const Key('export-share-yes'),
    );
    if (!ok) return;
    final dir = await ExportScreen.tempDirectory();
    final file = File('${dir.path}/$_fileName');
    _shareCopy = _shareCopyIn(dir);
    try {
      await file.writeAsString(const JsonEncoder.withIndent('  ').convert(data), flush: true);
      await ExportScreen.shareFile(file.path);
    } finally {
      if (await file.exists()) await file.delete(); // our copy; share_plus's own copy goes in dispose()
    }
  }

  static int _count(Object? list) => list is List ? list.length : 0;

  static String _masked(String? phone) => phone == null || phone.length < 4 ? '' : '•••• ${phone.substring(phone.length - 4)}';

  List<Widget> _summary(AppLocalizations l10n, Map<String, dynamic> d) {
    final identity = d['identity'] as Map<String, dynamic>? ?? const {};
    final card = d['chapterCard'] as Map<String, dynamic>?;
    final answers = card == null ? 0 : card.values.where((v) => v != null && !(v is List && v.isEmpty)).length;
    final rows = <(String, String)>[
      (l10n.exportName, identity['name'] as String? ?? ''),
      if (d['phone'] != null) (l10n.exportPhone, _masked(d['phone'] as String)),
      if (d['createdAt'] != null) (l10n.exportSince, DateFormat.yMMMd(AppScope.read(context).languageCode).format(DateTime.parse(d['createdAt'] as String).toLocal())),
      (l10n.exportVerification, d['verificationStatus'] == 'approved' ? l10n.exportVerified : l10n.exportNotVerified),
      (l10n.exportAnswers, '$answers'),
      (l10n.exportPhotos, '${_count(d['photos'])}'),
      (l10n.exportMatches, '${_count(d['matches'])}'),
      (l10n.exportMessages, '${_count(d['myMessages'])}'),
      (l10n.exportRequestsSent, '${_count(d['requestsSent'])}'),
      (l10n.exportRequestsReceived, '${_count(d['requestsReceived'])}'),
      (l10n.exportReports, '${_count(d['reports'])}'),
      (l10n.exportTickets, '${_count(d['supportTickets'])}'),
      (l10n.exportPayments, '${_count(d['payments'])}'),
      (l10n.exportConsents, '${_count(d['consents'])}'),
    ];
    return [for (final (q, a) in rows) FieldRow(label: q, value: a)];
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final data = _data;
    final e = _error;
    return StepPage(
      title: l10n.exportTitle,
      body: l10n.exportBody,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      primary: data == null
          ? PrimaryButton(key: const Key('export-load'), label: l10n.exportLoad, busy: _busy, onPressed: _load)
          : SecondaryButton(key: const Key('export-share'), label: l10n.exportShare, icon: Icons.ios_share, onPressed: _share),
      children: [
        if (e != null) ErrorState(message: errorMessage(l10n, e), offline: e is ApiException && e.isNetwork, onRetry: _load),
        if (data != null) Column(key: const Key('export-summary'), crossAxisAlignment: CrossAxisAlignment.stretch, children: _summary(l10n, data)),
      ],
    );
  }
}

/// H6: what deleting the account does, then one more confirmation.
class DeleteAccountScreen extends StatefulWidget {
  const DeleteAccountScreen({super.key});

  @override
  State<DeleteAccountScreen> createState() => _DeleteAccountScreenState();
}

class _DeleteAccountScreenState extends State<DeleteAccountScreen> {
  bool _busy = false;
  Object? _error;

  /// Slice iOS-3: the server cannot stop an Apple subscription, so deleting the account would not stop Apple charging.
  /// True when the member's plan renews through Apple; on iPhone also when the plan couldn't be checked.
  bool _appleRenews = false;

  @override
  void initState() {
    super.initState();
    _checkPlan();
  }

  Future<void> _checkPlan() async {
    final state = AppScope.read(context);
    bool apple;
    try {
      final current = (await state.plans())['current'] as Map<String, dynamic>?;
      apple = current?['store'] == 'app_store' && current?['autoRenew'] == true;
    } on ApiException {
      apple = state.appStore != null;
    }
    if (mounted) setState(() => _appleRenews = apple);
  }

  Future<void> _delete() async {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.read(context);
    final nav = Navigator.of(context);
    final ok = await showConfirmDialog(
      context,
      title: l10n.deleteConfirmTitle,
      consequences: [if (_appleRenews) l10n.deleteAppleWarning, l10n.deleteWhat3],
      confirmLabel: l10n.deleteConfirmYes,
      cancelLabel: l10n.cancelButton,
      destructive: true,
      confirmKey: const Key('delete-yes'),
    );
    if (!ok || !mounted) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await state.deleteAccount();
      nav.popUntil((r) => r.isFirst); // the app shows "Your account is being deleted"
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final nav = Navigator.of(context);
    final e = _error;
    final appStore = AppScope.read(context).appStore;
    return StepPage(
      title: l10n.deleteTitle,
      onBack: () => nav.maybePop(),
      topActions: const [LanguageButton()],
      primary: PrimaryButton(
        key: const Key('delete-continue'),
        label: l10n.deleteAccountButton,
        icon: Icons.delete_outline,
        busy: _busy,
        onPressed: _delete,
      ),
      secondary: TextAction(key: const Key('delete-cancel'), label: l10n.keepAccountButton, onPressed: () => nav.maybePop()),
      children: [
        if (_appleRenews) ...[
          AppBanner(key: const Key('delete-apple-warning'), kind: BannerKind.warning, message: l10n.deleteAppleWarning),
          if (appStore != null)
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: TextAction(key: const Key('delete-apple-manage'), label: l10n.deleteAppleManage, onPressed: appStore.manageSubscriptions),
            ),
          const SizedBox(height: AppSpace.m),
        ],
        IconLine(icon: Icons.visibility_off_outlined, text: l10n.deleteWhat1),
        IconLine(icon: Icons.delete_outline, text: l10n.deleteWhat2),
        IconLine(icon: Icons.undo, text: l10n.deleteWhat3),
        if (!_appleRenews) IconLine(icon: Icons.workspace_premium_outlined, text: l10n.deleteWhat4),
        IconLine(icon: Icons.receipt_long_outlined, text: l10n.deleteWhat5),
        if (e != null) AppBanner(kind: BannerKind.error, message: errorMessage(l10n, e)),
      ],
    );
  }
}
