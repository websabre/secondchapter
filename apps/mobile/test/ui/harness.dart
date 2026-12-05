import 'package:cupertino_ui/cupertino_ui.dart' show GlobalCupertinoLocalizations;
import 'package:flutter_localizations/flutter_localizations.dart' show GlobalWidgetsLocalizations;
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/l10n/gen/app_localizations.dart';
import 'package:second_chapter/ui/ui.dart';

/// A phone-width page with the app theme, in [lang] at [scale] text size.
Widget wrap(Widget child, {String lang = 'en', double scale = 1, Key? boundary, bool reduceMotion = false}) => MaterialApp(
      debugShowCheckedModeBanner: false,
      theme: AppTheme.light(),
      locale: Locale(lang),
      supportedLocales: const [Locale('en'), Locale('te')],
      localizationsDelegates: const [
        AppLocalizations.delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      builder: (context, app) => MediaQuery(
        data: MediaQuery.of(context).copyWith(textScaler: TextScaler.linear(scale), disableAnimations: reduceMotion),
        child: app!,
      ),
      home: Scaffold(
        body: SingleChildScrollView(
          child: Align(
            alignment: Alignment.topCenter,
            child: RepaintBoundary(
              key: boundary,
              child: ColoredBox(
                color: AppColors.bg,
                child: Padding(padding: const EdgeInsets.all(AppSpace.screen), child: child),
              ),
            ),
          ),
        ),
      ),
    );

/// A 412 dp wide phone (a common mid-range Android), tall enough for any component at 200% text.
void phone(WidgetTester tester, {double height = 915}) {
  tester.view.physicalSize = Size(412, height);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
}
