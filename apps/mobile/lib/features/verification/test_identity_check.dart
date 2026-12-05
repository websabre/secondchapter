import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../../ui/ui.dart';

/// Test mode for the photo check, used only with the API's `fake` provider on local and staging servers.
///
/// This is the only file that uses the test-mode copy (identityTest*). The verification flow builds it only behind
/// `testToolsCompiled`, so a production build contains neither this widget nor its words.
/// test/release_copy_test.dart and tool/check_release_copy.sh keep it that way.
class TestIdentityCheck extends StatelessWidget {
  const TestIdentityCheck({super.key, required this.busy, required this.onResult});

  final bool busy;

  /// Called with "pass" or "fail".
  final ValueChanged<String> onResult;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        AppBanner(kind: BannerKind.warning, message: l10n.identityTestNote),
        const SizedBox(height: AppSpace.xl),
        SecondaryButton(key: const Key('identity-pass'), label: l10n.identityTestPass, onPressed: busy ? null : () => onResult('pass')),
        const SizedBox(height: AppSpace.m),
        SecondaryButton(key: const Key('identity-fail'), label: l10n.identityTestFail, onPressed: busy ? null : () => onResult('fail')),
      ],
    );
  }
}
