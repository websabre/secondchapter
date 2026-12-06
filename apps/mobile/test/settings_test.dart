// Slice H (docs/ui/screens/H-settings.md): Me in sections, notifications, language, who sees what, pause, a copy of
// your data with a safe share, and deleting the account.
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/ui/ui.dart';
import 'package:second_chapter/features/settings/settings_screens.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

Future<void> start(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await openMe(tester);
}

Map<String, dynamic> fullExport() => {
      'formatVersion': 2, 'memberId': 'me', 'phone': '+919000000001', 'language': 'en', 'status': 'active',
      'createdAt': '2026-11-02T10:00:00Z', 'identity': {'name': 'Lakshmi', 'gender': 'woman'},
      'chapterCard': {'maritalStatus': 'widowed', 'children': 'two', 'oneLine': 'Teacher', 'nonNegotiables': <String>[], 'relocation': null},
      'verificationStatus': 'approved',
      'consents': [{}, {}], 'photos': [{}], 'matches': [{}, {}], 'myMessages': [{}, {}, {}],
      'requestsSent': [{}], 'requestsReceived': [{}, {}], 'reports': <Object>[], 'supportTickets': [{}], 'payments': <Object>[],
    };

void main() {
  testWidgets('Me is grouped into four sections, each row saying where it leads', (tester) async {
    final h = verified();
    await start(tester, h);
    for (final title in ['Your profile', 'Safety and help', 'Settings', 'Account']) {
      await tester.scrollUntilVisible(find.text(title), 200);
      expect(find.text(title), findsOneWidget);
    }
    for (final key in ['open-profile', 'open-visibility', 'open-plans', 'open-support', 'open-my-reports', 'open-feedback',
      'open-notification-settings', 'open-language', 'open-privacy', 'logout', 'delete-account']) {
      expect(find.byKey(Key(key)), findsOneWidget, reason: key);
    }
    expect(find.descendant(of: find.byKey(const Key('open-language')), matching: find.text('English')), findsOneWidget);
  });

  testWidgets('a section title is read as a heading', (tester) async {
    final handle = tester.ensureSemantics();
    await start(tester, verified());
    await tester.scrollUntilVisible(find.text('Safety and help'), 200);
    expect(tester.getSemantics(find.text('Safety and help')).flagsCollection.isHeader, isTrue);
    handle.dispose();
  });

  testWidgets('Language: the big choices switch the app, and Me shows the new state', (tester) async {
    final h = verified();
    await start(tester, h);
    await tapKey(tester, 'open-language');
    await tester.tap(find.text('తెలుగు').last);
    await tester.pumpAndSettle();
    expect(h.settings.lang, 'te');
    expect(find.byType(LanguageSettingsScreen), findsOneWidget); // switching keeps you on the screen
    expect(find.text('భాష'), findsWidgets);
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.descendant(of: find.byKey(const Key('open-language')), matching: find.text('తెలుగు')), findsOneWidget);
  });

  testWidgets('Notifications says where updates appear, without switches, and opens Updates', (tester) async {
    final h = verified();
    await start(tester, h);
    await tapKey(tester, 'open-notification-settings');
    expect(find.text('Phone notifications are coming in a later version.'), findsOneWidget);
    expect(find.byType(Switch), findsNothing);
    await tapKey(tester, 'open-updates');
    expect(find.byKey(const Key('open-updates')), findsNothing);
  });

  testWidgets('Who sees what opens the per-step visibility screen from Me', (tester) async {
    final h = verified();
    await start(tester, h);
    await tapKey(tester, 'open-visibility');
    expect(find.byKey(const Key('save-visibility')), findsOneWidget);
  });

  testWidgets('Me shows Paused on Privacy when the account is paused', (tester) async {
    final h = verified();
    await start(tester, h);
    await tapKey(tester, 'open-privacy');
    await tapKey(tester, 'pause-switch');
    await tapKey(tester, 'confirm-yes');
    await tester.pageBack();
    await tester.pumpAndSettle();
    expect(find.descendant(of: find.byKey(const Key('open-privacy')), matching: find.text('Paused')), findsOneWidget);
  });

  testWidgets('the data summary shows counts and a masked phone, not raw data', (tester) async {
    final h = verified()..api.exportPayload = fullExport();
    await start(tester, h);
    await tapKey(tester, 'open-privacy');
    await tapKey(tester, 'export');
    await tapKey(tester, 'export-load');
    expect(find.text('•••• 0001'), findsOneWidget);
    expect(find.text('+919000000001'), findsNothing);
    expect(find.text('Verified'), findsOneWidget);
    final rows = {for (final r in tester.widgetList<FieldRow>(find.byType(FieldRow))) r.label: r.value};
    expect(rows['Messages you sent'], '3');
    expect(rows['Matches'], '2');
    expect(rows['Profile answers'], '3'); // empty answers aren't counted
    expect(find.textContaining('{'), findsNothing);
  });

  testWidgets('Share warns first, shares one file, and deletes it from the phone', (tester) async {
    final dir = Directory.systemTemp.createTempSync('export');
    addTearDown(() => dir.deleteSync(recursive: true));
    final shared = <String>[];
    var existedWhenShared = false;
    final oldDir = ExportScreen.tempDirectory;
    final oldShare = ExportScreen.shareFile;
    ExportScreen.tempDirectory = () async => dir;
    final pluginCopy = File('${dir.path}/share_plus/second-chapter-data.json');
    ExportScreen.shareFile = (path) async {
      shared.add(path);
      existedWhenShared = File(path).existsSync() && File(path).readAsStringSync().contains('Lakshmi');
      pluginCopy
        ..createSync(recursive: true)
        ..writeAsStringSync(File(path).readAsStringSync()); // what share_plus does on Android
    };
    addTearDown(() {
      ExportScreen.tempDirectory = oldDir;
      ExportScreen.shareFile = oldShare;
    });

    pluginCopy
      ..createSync(recursive: true)
      ..writeAsStringSync('left from a share before the app was closed');
    final h = verified()..api.exportPayload = fullExport();
    await start(tester, h);
    await tapKey(tester, 'open-privacy');
    await tapKey(tester, 'export');
    expect(pluginCopy.existsSync(), isFalse); // a leftover copy is cleared on the next visit
    await tapKey(tester, 'export-load');

    await tapKey(tester, 'export-share');
    expect(find.text('Anyone you share this file with can read your messages and profile.'), findsOneWidget);
    await tapKey(tester, 'confirm-cancel');
    expect(shared, isEmpty);

    await tapKey(tester, 'export-share');
    await tester.tap(find.byKey(const Key('export-share-yes')));
    for (var i = 0; i < 5; i++) {
      await tester.pump();
      await tester.runAsync(() => Future<void>.delayed(const Duration(milliseconds: 50))); // real file I/O
    }
    await tester.pumpAndSettle();
    expect(shared, hasLength(1));
    expect(existedWhenShared, isTrue);
    expect(File(shared.single).existsSync(), isFalse);
    expect(pluginCopy.existsSync(), isTrue); // the receiving app may still be reading it

    await tester.tap(find.byType(BackButton));
    for (var i = 0; i < 10; i++) {
      await tester.pump();
      await tester.runAsync(() => Future<void>.delayed(const Duration(milliseconds: 50)));
    }
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('export-summary')), findsNothing);
    expect(pluginCopy.existsSync(), isFalse); // gone once the member leaves the screen
  });

  testWidgets('Delete my account explains first; Keep my account changes nothing', (tester) async {
    final h = verified();
    await start(tester, h);
    await tapKey(tester, 'delete-account');
    expect(find.text('No one can see you from now on.'), findsOneWidget);
    expect(find.text('Payment records we must keep for our accounts are kept without your name or number.'), findsOneWidget);
    await tapKey(tester, 'delete-cancel');
    expect(h.api.deleted, isFalse);
    expect(find.byKey(const Key('delete-account')), findsOneWidget);

    await tapKey(tester, 'delete-account');
    await tapKey(tester, 'delete-continue');
    await tapKey(tester, 'confirm-cancel');
    expect(h.api.deleted, isFalse);
  });
}
