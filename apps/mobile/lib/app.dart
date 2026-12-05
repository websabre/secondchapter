import 'package:cupertino_ui/cupertino_ui.dart' show GlobalCupertinoLocalizations;
import 'package:flutter_localizations/flutter_localizations.dart' show GlobalWidgetsLocalizations;
import 'package:material_ui/material_ui.dart';

import 'app_state.dart';
import 'features/home/home_shell.dart';
import 'features/onboarding/profile_flow.dart';
import 'features/onboarding/sign_in_flow.dart';
import 'l10n/gen/app_localizations.dart';
import 'ui/theme.dart';

/// Launch languages. Hindi is next: add lib/l10n/app_hi.arb and Locale('hi') here.
const supportedAppLocales = [Locale('en'), Locale('te')];

class SecondChapterApp extends StatefulWidget {
  const SecondChapterApp({super.key, required this.state});

  final AppState state;

  @override
  State<SecondChapterApp> createState() => _SecondChapterAppState();
}

class _SecondChapterAppState extends State<SecondChapterApp> {
  @override
  void initState() {
    super.initState();
    widget.state.start();
  }

  @override
  Widget build(BuildContext context) {
    return AppScope(
      state: widget.state,
      child: ListenableBuilder(
        listenable: widget.state,
        builder: (context, _) => MaterialApp(
          onGenerateTitle: (context) => AppLocalizations.of(context).appTitle,
          debugShowCheckedModeBanner: false, // it covers the language button in debug builds
          theme: AppTheme.light(),
          locale: widget.state.locale, // null follows the phone (Telugu phones open in Telugu)
          supportedLocales: supportedAppLocales,
          localizationsDelegates: const [
            AppLocalizations.delegate,
            GlobalMaterialLocalizations.delegate,
            GlobalWidgetsLocalizations.delegate,
            GlobalCupertinoLocalizations.delegate,
          ],
          home: const _Root(),
        ),
      ),
    );
  }
}

/// One screen per stage. Keys keep each flow's state while the language changes.
class _Root extends StatelessWidget {
  const _Root();

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    return switch (state.stage) {
      Stage.loading => const Scaffold(body: Center(child: CircularProgressIndicator())),
      Stage.chooseLanguage => const LanguageScreen(key: ValueKey('language')),
      Stage.signedOut => const SignInFlow(key: ValueKey('sign-in')),
      Stage.locked => const UnlockScreen(key: ValueKey('unlock')),
      Stage.consent => const ConsentScreen(key: ValueKey('consent')),
      Stage.identity => const IdentityFlow(key: ValueKey('identity')),
      Stage.offerBiometric => const BiometricOfferScreen(key: ValueKey('offer-biometric')),
      Stage.home => const HomeShell(key: ValueKey('home')),
      Stage.underage => MessageScreen(key: const ValueKey('underage'), title: l10n.underageTitle, body: l10n.underageBody),
      Stage.deleted => MessageScreen(
          key: const ValueKey('deleted'),
          title: l10n.deletedTitle,
          body: l10n.deletedBody,
          action: l10n.continueButton,
          onAction: state.backToStart,
        ),
    };
  }
}
