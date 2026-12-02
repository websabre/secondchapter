import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> openProfile(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await tapKey(tester, 'open-profile');
}

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  testWidgets('Chapter Card is one question per screen and skips custody when there are no children', (tester) async {
    final h = Harness.onboarded();
    await openProfile(tester, h);
    expect(find.text('A few questions are still unanswered.'), findsOneWidget);
    await tapKey(tester, 'section-card');

    expect(find.text('Your marital status'), findsOneWidget);
    await tapKey(tester, 'opt-widowed');
    await tapKey(tester, 'card-next');
    await tapKey(tester, 'opt-0');
    await tapKey(tester, 'card-next');
    expect(find.text('Who do you live with now?'), findsOneWidget); // custody question skipped
    await tapKey(tester, 'opt-with_parents');
    await tapKey(tester, 'card-next');
    await tapKey(tester, 'opt-within_state');
    await tapKey(tester, 'card-next');
    await tapKey(tester, 'card-next'); // obligations: optional
    await tapKey(tester, 'opt-no_smoking');
    await tapKey(tester, 'save-card');

    expect(h.api.lastCardSaved, containsPair('maritalStatus', 'widowed'));
    expect(h.api.lastCardSaved, containsPair('children', 0));
    expect(h.api.lastCardSaved!['nonNegotiables'], ['no_smoking']);
  });

  testWidgets('Next stays disabled until a required question is answered', (tester) async {
    final h = Harness.onboarded();
    await openProfile(tester, h);
    await tapKey(tester, 'section-card');
    expect(tester.widget<FilledButton>(find.byKey(const Key('card-next'))).onPressed, isNull);
  });

  testWidgets('a rejected photo shows the reason, how to fix it, and an appeal', (tester) async {
    final h = Harness.onboarded();
    h.api.photos.add({'id': 'p1', 'position': 0, 'status': 'rejected', 'reasonCode': 'group_photo'});
    await openProfile(tester, h);
    await tapKey(tester, 'section-photos');

    expect(find.text('Not approved'), findsOneWidget);
    expect(find.text('Group photo: use a photo of just you.'), findsOneWidget);
    await tapKey(tester, 'photo-appeal-p1');
    expect(find.text('Appeal sent'), findsOneWidget);
  });

  testWidgets('adding a photo sends it for review', (tester) async {
    final h = Harness.onboarded();
    await openProfile(tester, h);
    await tapKey(tester, 'section-photos');
    await tapKey(tester, 'add-photo');

    expect(find.text('Waiting for review'), findsOneWidget);
    expect(h.picker.picks, 1);
  });

  testWidgets('a line with contact details is rejected with a reason and can be appealed', (tester) async {
    final h = Harness.onboarded();
    await openProfile(tester, h);
    await tapKey(tester, 'section-one-line');
    await tester.enterText(find.byKey(const Key('one-line')), 'Call me 9876543210');
    await tapKey(tester, 'save-line');

    expect(find.byKey(const Key('line-reason')), findsOneWidget);
    expect(find.textContaining('contact or payment details'), findsOneWidget);
    await tapKey(tester, 'line-appeal');
    expect(find.text('Appeal sent'), findsOneWidget);
  });

  testWidgets('visibility: choose when an answer becomes visible', (tester) async {
    final h = Harness.onboarded();
    await openProfile(tester, h);
    await tapKey(tester, 'section-visibility');
    await tapKey(tester, 'rung-relocation');
    await tester.tap(find.text('After name and phone are shared').last);
    await tester.pumpAndSettle();
    await tapKey(tester, 'save-visibility');

    expect(h.api.rungs['relocation'], 3);
    expect(h.api.rungs.containsKey('marital_status'), isTrue);
  });

  testWidgets('details: city from the list and languages', (tester) async {
    final h = Harness.onboarded();
    await openProfile(tester, h);
    await tapKey(tester, 'section-details');
    await tapKey(tester, 'city');
    await tester.tap(find.text('Visakhapatnam').last);
    await tester.pumpAndSettle();
    await tapKey(tester, 'lang-te');
    await tapKey(tester, 'save-details');

    expect(h.api.details['city'], 'visakhapatnam');
    expect(h.api.details['languages'], ['te']);
  });
}
