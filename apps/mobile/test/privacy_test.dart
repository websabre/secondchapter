import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> openPrivacy(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await openMe(tester);
  await tapKey(tester, 'open-privacy');
}

void main() {
  Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

  testWidgets('pause and resume are one switch', (tester) async {
    final h = verified();
    await openPrivacy(tester, h);
    expect(tester.widget<SwitchListTile>(find.byKey(const Key('pause-switch'))).value, isFalse);
    await tapKey(tester, 'pause-switch');
    expect(h.api.memberStatus, 'paused');
    expect(tester.widget<SwitchListTile>(find.byKey(const Key('pause-switch'))).value, isTrue);
    await tapKey(tester, 'pause-switch');
    expect(h.api.memberStatus, 'active');
  });

  testWidgets('consents show their wording and withdrawing verification asks first', (tester) async {
    final h = verified();
    await openPrivacy(tester, h);
    expect(find.text('Check my marital status.'), findsOneWidget);
    expect(find.text('To withdraw this, delete your account below.'), findsOneWidget);
    await tapKey(tester, 'withdraw-verification');
    expect(find.text('Withdraw verification consent?'), findsOneWidget);
    await tapKey(tester, 'withdraw-yes');
    expect(find.textContaining('Withdrawn on'), findsOneWidget);
    expect(find.byKey(const Key('withdraw-verification')), findsNothing);
  });

  testWidgets('a copy of my data is shown', (tester) async {
    final h = verified();
    await openPrivacy(tester, h);
    await tapKey(tester, 'export');
    expect(h.api.exports, 1);
    expect(find.byKey(const Key('export-json')), findsOneWidget);
    expect(find.textContaining('Lakshmi'), findsOneWidget);
  });
}
