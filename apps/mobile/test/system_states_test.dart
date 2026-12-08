import 'dart:io';

import 'package:flutter/foundation.dart' show debugDefaultTargetPlatformOverride;
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app_state.dart';
import 'package:second_chapter/app_version.dart';
import 'package:second_chapter/features/home/home_shell.dart';
import 'package:second_chapter/features/onboarding/sign_in_flow.dart';
import 'package:second_chapter/services/app_store.dart';

import 'support/fake_api.dart';

// Slice K (docs/ui/screens/K-system-states.md): no internet, not answering, maintenance, forced update and an
// ended session, plus the status check when the app comes back to the foreground.

Future<void> launch(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
}

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> foreground(WidgetTester tester) async {
  tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.inactive);
  tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.paused);
  tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.inactive);
  tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.resumed);
  await tester.pumpAndSettle();
}

void main() {
  group('when the app opens (K1 to K4)', () {
    testWidgets('no internet shows K1 and keeps the saved session; Try again goes on once it is back', (tester) async {
      final h = Harness.onboarded()..api.statusCode = 0;
      await launch(tester, h);
      expect(find.byKey(const Key('stage-offline')), findsOneWidget);
      expect(find.text('No internet connection'), findsOneWidget);
      expect(h.session.refresh, 'r');

      h.api.statusCode = 200;
      await tapKey(tester, 'system-retry');
      expect(find.byType(HomeShell), findsOneWidget);
    });

    testWidgets('no internet while refreshing the session also shows K1, and keeps it', (tester) async {
      final h = Harness.onboarded()..api.refreshFailStatus = 0;
      await launch(tester, h);
      expect(find.byKey(const Key('stage-offline')), findsOneWidget);
      expect(h.session.refresh, 'r');
    });

    testWidgets('a server error shows K2, saying it is on our side', (tester) async {
      final h = Harness.onboarded()..api.statusCode = 503;
      await launch(tester, h);
      expect(find.byKey(const Key('stage-unreachable')), findsOneWidget);
      expect(find.text('This is on our side, not your phone. Please try again in a few minutes.'), findsOneWidget);
    });

    testWidgets('maintenance shows K3 with the expected end; Try again after it ends goes on', (tester) async {
      final h = Harness.onboarded()
        ..api.maintenance = true
        ..api.maintenanceUntil = DateTime.now().toUtc().add(const Duration(hours: 1)).toIso8601String();
      await launch(tester, h);
      expect(find.byKey(const Key('stage-maintenance')), findsOneWidget);
      expect(find.textContaining('We expect to be back by Today,'), findsOneWidget);

      await tapKey(tester, 'system-retry');
      expect(find.byKey(const Key('stage-maintenance')), findsOneWidget, reason: 'still on');

      h.api.maintenance = false;
      await tapKey(tester, 'system-retry');
      expect(find.byType(HomeShell), findsOneWidget);
    });

    testWidgets('maintenance without an end time shows no time', (tester) async {
      final h = Harness.onboarded()..api.maintenance = true;
      await launch(tester, h);
      expect(find.byKey(const Key('maintenance-until')), findsNothing);
    });

    testWidgets("the states speak the member's chosen language", (tester) async {
      final h = Harness.onboarded()..settings.lang = 'te'..api.statusCode = 0;
      await launch(tester, h);
      expect(find.text('ఇంటర్నెట్ కనెక్షన్ లేదు'), findsOneWidget);
    });

    testWidgets('maintenance shows before sign-in too', (tester) async {
      final h = Harness()..api.maintenance = true;
      await launch(tester, h);
      expect(find.byKey(const Key('stage-maintenance')), findsOneWidget);
    });

    group('forced update', () {
      late Future<bool> Function() original;
      setUp(() => original = AppStore.open);
      tearDown(() => AppStore.open = original);

      testWidgets('an older app shows K4, and the button opens the store', (tester) async {
        var opened = 0;
        AppStore.open = () async {
          opened++;
          return true;
        };
        final h = Harness.onboarded()..api.minAppVersion = '99.0.0';
        await launch(tester, h);
        expect(find.byKey(const Key('stage-update')), findsOneWidget);
        await tapKey(tester, 'update-open-store');
        expect(opened, 1);
        expect(find.byKey(const Key('update-store-fallback')), findsNothing);
      });

      testWidgets('with no store, the member is told how to find it', (tester) async {
        AppStore.open = () async => false;
        final h = Harness.onboarded()..api.minAppVersion = '99.0.0';
        await launch(tester, h);
        await tapKey(tester, 'update-open-store');
        expect(find.text('Open the Play Store app and search for Second Chapter.'), findsOneWidget);
      });

      testWidgets('on iPhone it names the App Store, and says how to find the app', (tester) async {
        debugDefaultTargetPlatformOverride = TargetPlatform.iOS;
        addTearDown(() => debugDefaultTargetPlatformOverride = null);
        AppStore.open = () async => false;
        final h = Harness.onboarded()..api.minAppVersion = '99.0.0';
        await launch(tester, h);
        expect(find.text('Update on App Store'), findsOneWidget);
        expect(find.textContaining('Play Store'), findsNothing);
        await tapKey(tester, 'update-open-store');
        expect(find.text('Open the App Store app and search for Second Chapter.'), findsOneWidget);
        debugDefaultTargetPlatformOverride = null;
      });

      test('the store link: Play Store on Android; on iPhone only once the App Store ID is set', () {
        expect(AppStore.listing(TargetPlatform.android).map((u) => u.toString()),
            ['market://details?id=com.secondchapter.app', 'https://play.google.com/store/apps/details?id=com.secondchapter.app']);
        expect(appStoreId, isEmpty); // tests build without APP_STORE_ID
        expect(AppStore.listing(TargetPlatform.iOS), isEmpty);
      });

      testWidgets('update comes before maintenance', (tester) async {
        final h = Harness.onboarded()
          ..api.minAppVersion = '99.0.0'
          ..api.maintenance = true;
        await launch(tester, h);
        expect(find.byKey(const Key('stage-update')), findsOneWidget);
      });

      testWidgets('this version or an older minimum goes on as usual', (tester) async {
        final h = Harness.onboarded()..api.minAppVersion = appVersion;
        await launch(tester, h);
        expect(find.byType(HomeShell), findsOneWidget);
      });
    });
  });

  group('session (K5)', () {
    testWidgets('a refused session shows K5 and clears it; Sign in opens the phone-number screen', (tester) async {
      final h = Harness.onboarded()..api.refreshFailStatus = 401;
      await launch(tester, h);
      expect(find.byKey(const Key('stage-session-expired')), findsOneWidget);
      expect(find.text('For your safety, you were signed out on this phone. Your profile, matches and chats are kept.'), findsOneWidget);
      expect(h.session.refresh, isNull);

      await tapKey(tester, 'session-sign-in');
      expect(find.byType(SignInFlow), findsOneWidget);
    });

    testWidgets('a session refused while in the app shows K5', (tester) async {
      final h = Harness.onboarded();
      await launch(tester, h);
      expect(find.byType(HomeShell), findsOneWidget);
      h.api.refreshFailStatus = 401;
      h.api.refreshErrorCode = 'token_reused';
      expect(await h.state.refreshTokens(), isFalse);
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('stage-session-expired')), findsOneWidget);
    });

    testWidgets('a suspended or deleted account goes to sign-in without saying nothing is lost', (tester) async {
      final h = Harness.onboarded()
        ..api.refreshFailStatus = 401
        ..api.refreshErrorCode = 'account_inactive';
      await launch(tester, h);
      expect(find.byType(SignInFlow), findsOneWidget);
      expect(find.byKey(const Key('stage-session-expired')), findsNothing);
      expect(h.session.refresh, isNull);
    });

    testWidgets('a server error while refreshing keeps the session (before: it signed the member out)', (tester) async {
      final h = Harness.onboarded();
      await launch(tester, h);
      h.api.refreshFailStatus = 500;
      expect(await h.state.refreshTokens(), isFalse);
      await tester.pumpAndSettle();
      expect(find.byType(HomeShell), findsOneWidget);
      expect(h.session.refresh, isNotNull);
    });

    testWidgets('a server error at start shows K2 and keeps the session for Try again', (tester) async {
      final h = Harness.onboarded()..api.refreshFailStatus = 500;
      await launch(tester, h);
      expect(find.byKey(const Key('stage-unreachable')), findsOneWidget);
      expect(h.session.refresh, 'r');
      h.api.refreshFailStatus = null;
      await tapKey(tester, 'system-retry');
      expect(find.byType(HomeShell), findsOneWidget);
    });
  });

  group('back in the foreground', () {
    testWidgets('maintenance switched on meanwhile shows K3; when it ends, coming back goes on by itself', (tester) async {
      final h = Harness.onboarded();
      var clock = DateTime(2026, 12, 6, 10);
      h.state.now = () => clock;
      await launch(tester, h);
      expect(find.byType(HomeShell), findsOneWidget);

      h.api.maintenance = true;
      clock = clock.add(const Duration(minutes: 2));
      await foreground(tester);
      expect(find.byKey(const Key('stage-maintenance')), findsOneWidget);

      h.api.maintenance = false;
      await foreground(tester);
      expect(find.byType(HomeShell), findsOneWidget);
    });

    testWidgets('an app made too old meanwhile shows K4', (tester) async {
      final h = Harness.onboarded();
      var clock = DateTime(2026, 12, 6, 10);
      h.state.now = () => clock;
      await launch(tester, h);
      h.api.minAppVersion = '99.0.0';
      clock = clock.add(const Duration(minutes: 2));
      await foreground(tester);
      expect(find.byKey(const Key('stage-update')), findsOneWidget);
    });

    testWidgets('the status is read at most once a minute', (tester) async {
      final h = Harness.onboarded();
      var clock = DateTime(2026, 12, 6, 10);
      h.state.now = () => clock;
      await launch(tester, h);
      expect(h.api.statusCalls, 1);
      clock = clock.add(const Duration(seconds: 30));
      await foreground(tester);
      expect(h.api.statusCalls, 1);
      clock = clock.add(const Duration(seconds: 31));
      await foreground(tester);
      expect(h.api.statusCalls, 2);
    });

    testWidgets('a status that cannot be read in the foreground leaves the member where they are', (tester) async {
      final h = Harness.onboarded();
      var clock = DateTime(2026, 12, 6, 10);
      h.state.now = () => clock;
      await launch(tester, h);
      h.api.statusCode = 0;
      clock = clock.add(const Duration(minutes: 2));
      await foreground(tester);
      expect(find.byType(HomeShell), findsOneWidget);
      expect(h.state.stage, Stage.home);
    });
  });

  group('versions', () {
    test('older, same and newer', () {
      expect(isOlderVersion('1.0.0', '1.0.1'), isTrue);
      expect(isOlderVersion('1.9.0', '1.10.0'), isTrue, reason: 'numbers, not text');
      expect(isOlderVersion('1.0.0', '1.0.0'), isFalse);
      expect(isOlderVersion('1.0.0', '0.9.9'), isFalse);
      expect(isOlderVersion('2.0.0', '1.99.99'), isFalse);
    });

    test('anything unreadable never blocks', () {
      expect(isOlderVersion('1.0.0', '2'), isFalse);
      expect(isOlderVersion('1.0.0', 'abc'), isFalse);
    });

    test('appVersion matches pubspec.yaml', () {
      final line = File('pubspec.yaml').readAsLinesSync().firstWhere((l) => l.startsWith('version:'));
      expect(line.split(':').last.trim().split('+').first, appVersion);
    });

    test('appPackageId matches the Gradle applicationId', () {
      final gradle = File('android/app/build.gradle.kts').readAsStringSync();
      expect(RegExp(r'applicationId\s*=\s*"([^"]+)"').firstMatch(gradle)!.group(1), appPackageId);
    });

    test('appBundleId matches every Runner build configuration in the Xcode project', () {
      final project = File('ios/Runner.xcodeproj/project.pbxproj').readAsStringSync();
      final ids = RegExp(r'PRODUCT_BUNDLE_IDENTIFIER = ([^;]+);').allMatches(project).map((m) => m.group(1)).where((id) => !id!.endsWith('Tests')).toSet();
      expect(ids, {appBundleId});
    });
  });
}
