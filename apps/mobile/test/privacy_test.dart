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

  testWidgets('pause asks first and says what happens; turning it off is one tap', (tester) async {
    final h = verified();
    await openPrivacy(tester, h);
    expect(find.text('Your account is active'), findsOneWidget);
    await tapKey(tester, 'pause-switch');
    expect(find.text('Pause your account?'), findsOneWidget);
    expect(find.text('Your matches and chats stay.'), findsOneWidget);
    await tapKey(tester, 'confirm-cancel');
    expect(h.api.memberStatus, 'active');

    await tapKey(tester, 'pause-switch');
    await tapKey(tester, 'confirm-yes');
    expect(h.api.memberStatus, 'paused');
    expect(find.text('Your account is paused'), findsOneWidget);
    await tapKey(tester, 'pause-switch'); // Turn off pause: no dialog
    expect(h.api.memberStatus, 'active');
  });

  testWidgets('consents show their wording and withdrawing verification asks first', (tester) async {
    final h = verified();
    await openPrivacy(tester, h);
    expect(find.text('Check my marital status.'), findsOneWidget);
    expect(find.text('To withdraw this, delete your account. It is the last item in Me.'), findsOneWidget);
    await tapKey(tester, 'withdraw-verification');
    expect(find.text('Withdraw verification consent?'), findsOneWidget);
    await tapKey(tester, 'withdraw-yes');
    expect(find.textContaining('Withdrawn on'), findsOneWidget);
    expect(find.byKey(const Key('withdraw-verification')), findsNothing);
  });

  testWidgets('a copy of my data is shown as a readable summary', (tester) async {
    final h = verified();
    await openPrivacy(tester, h);
    await tapKey(tester, 'export');
    expect(h.api.exports, 0); // nothing fetched until asked
    await tapKey(tester, 'export-load');
    expect(h.api.exports, 1);
    expect(find.byKey(const Key('export-summary')), findsOneWidget);
    expect(find.textContaining('Lakshmi'), findsOneWidget);
  });
}
