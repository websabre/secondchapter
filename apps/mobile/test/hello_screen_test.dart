import 'dart:convert';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:second_chapter/api/status_api.dart';
import 'package:second_chapter/app.dart';

const _okBody = {
  'status': 'ok',
  'service': 'second-chapter-api',
  'version': 'test',
  'environment': 'staging',
  'serverTime': '2026-12-01T10:00:00Z',
};

StatusApi _api({bool up = true, List<bool>? sequence}) {
  var call = 0;
  return StatusApi(
    baseUrl: 'http://api.test',
    client: MockClient((request) async {
      expect(request.url.toString(), 'http://api.test/v1/status');
      final ok = sequence != null ? sequence[call++] : up;
      return ok
          ? http.Response(jsonEncode(_okBody), 200, headers: {'content-type': 'application/json'})
          : http.Response('', 503);
    }),
  );
}

/// A small mid-range phone: 360 x 640 logical pixels.
void _smallPhone(WidgetTester tester) {
  tester.view.physicalSize = const Size(720, 1280);
  tester.view.devicePixelRatio = 2.0;
  addTearDown(tester.view.reset);
}

void main() {
  testWidgets('shows the English welcome and the server status', (tester) async {
    await tester.pumpWidget(SecondChapterApp(statusApi: _api(), initialLocale: const Locale('en')));
    expect(find.text('Welcome'), findsOneWidget);
    expect(find.text('Checking the connection…'), findsOneWidget);

    await tester.pumpAndSettle();
    expect(find.text('Connected to the server (staging)'), findsOneWidget);
  });

  testWidgets('switches between English and Telugu', (tester) async {
    await tester.pumpWidget(SecondChapterApp(statusApi: _api(), initialLocale: const Locale('en')));
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const Key('switch-language')));
    await tester.pumpAndSettle();
    expect(find.text('స్వాగతం'), findsOneWidget);
    expect(find.text('English'), findsOneWidget);

    await tester.tap(find.byKey(const Key('switch-language')));
    await tester.pumpAndSettle();
    expect(find.text('Welcome'), findsOneWidget);
  });

  testWidgets('follows a Telugu phone language', (tester) async {
    tester.platformDispatcher.localesTestValue = const [Locale('te', 'IN')];
    addTearDown(tester.platformDispatcher.clearLocalesTestValue);

    await tester.pumpWidget(SecondChapterApp(statusApi: _api()));
    await tester.pumpAndSettle();

    expect(find.text('స్వాగతం'), findsOneWidget);
  });

  testWidgets('explains an unreachable server and recovers on retry', (tester) async {
    await tester.pumpWidget(SecondChapterApp(statusApi: _api(sequence: [false, true]), initialLocale: const Locale('en')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('server-unreachable')), findsOneWidget);
    await tester.tap(find.byKey(const Key('retry')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('server-connected')), findsOneWidget);
  });

  for (final locale in const [Locale('en'), Locale('te')]) {
    testWidgets('text at 200% fits a small phone without overflow (${locale.languageCode})', (tester) async {
      _smallPhone(tester);
      tester.platformDispatcher.textScaleFactorTestValue = 2.0;
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

      await tester.pumpWidget(SecondChapterApp(statusApi: _api(up: false), initialLocale: locale));
      await tester.pumpAndSettle();

      expect(tester.takeException(), isNull);
      expect(find.byKey(const Key('retry')), findsOneWidget);
    });
  }

  testWidgets('meets Android tap-target, label and contrast guidelines', (tester) async {
    _smallPhone(tester);
    final handle = tester.ensureSemantics();
    await tester.pumpWidget(SecondChapterApp(statusApi: _api(up: false), initialLocale: const Locale('en')));
    await tester.pumpAndSettle();

    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
    await expectLater(tester, meetsGuideline(textContrastGuideline));
    handle.dispose();
  });

  testWidgets('language button has a screen-reader label', (tester) async {
    final handle = tester.ensureSemantics();
    await tester.pumpWidget(SecondChapterApp(statusApi: _api(), initialLocale: const Locale('en')));
    await tester.pumpAndSettle();

    expect(find.bySemanticsLabel('Show the app in Telugu'), findsOneWidget);
    handle.dispose();
  });
}
