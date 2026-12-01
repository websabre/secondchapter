import 'package:cupertino_ui/cupertino_ui.dart' show GlobalCupertinoLocalizations;
import 'package:flutter_localizations/flutter_localizations.dart' show GlobalWidgetsLocalizations;
import 'package:material_ui/material_ui.dart';

import 'api/status_api.dart';
import 'features/hello/hello_screen.dart';
import 'l10n/gen/app_localizations.dart';
import 'theme/app_theme.dart';

/// Launch languages. Hindi is next: add lib/l10n/app_hi.arb and Locale('hi') here.
const supportedAppLocales = [Locale('en'), Locale('te')];

class SecondChapterApp extends StatefulWidget {
  const SecondChapterApp({super.key, required this.statusApi, this.initialLocale});

  final StatusApi statusApi;

  /// Null follows the phone's language (Telugu phones open in Telugu).
  final Locale? initialLocale;

  @override
  State<SecondChapterApp> createState() => _SecondChapterAppState();
}

class _SecondChapterAppState extends State<SecondChapterApp> {
  Locale? _locale;

  @override
  void initState() {
    super.initState();
    _locale = widget.initialLocale;
  }

  // TODO(M2): persist the choice and send it to the API as the member's language.
  void _toggleLanguage(BuildContext context) {
    final current = Localizations.localeOf(context).languageCode;
    setState(() => _locale = Locale(current == 'te' ? 'en' : 'te'));
  }

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      onGenerateTitle: (context) => AppLocalizations.of(context).appTitle,
      theme: AppTheme.light(),
      locale: _locale,
      supportedLocales: supportedAppLocales,
      localizationsDelegates: const [
        AppLocalizations.delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      home: Builder(
        builder: (context) => HelloScreen(
          statusApi: widget.statusApi,
          onSwitchLanguage: () => _toggleLanguage(context),
        ),
      ),
    );
  }
}
