import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';
import 'package:second_chapter/ui/ui.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> tapText(WidgetTester tester, String text) async {
  await tester.ensureVisible(find.text(text).last);
  await tester.tap(find.text(text).last);
  await tester.pumpAndSettle();
}

Future<void> openProfile(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await openMe(tester);
  await tapKey(tester, 'open-profile');
}

/// A member who has filled in the card: two children, living with parents, and a few other answers.
Harness filledIn() {
  final h = Harness.onboarded();
  h.api.details = {'familyName': 'Varma', 'city': 'hyderabad', 'languages': ['te'], 'community': null};
  h.api.card = {
    'marital_status': 'widowed', 'children': 2, 'children_live_with': 'with_me', 'living_arrangement': 'with_parents',
    'relocation': 'within_state', 'obligations': null, 'non_negotiables': ['no_smoking'],
  };
  h.api.oneLine = {'text': 'I love old Telugu songs.', 'status': 'approved', 'reasonCode': null};
  h.api.photos.add({'id': 'p1', 'position': 0, 'status': 'approved', 'reasonCode': null});
  return h;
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
    expect(find.text('Question 3 of 6'), findsOneWidget);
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
    expect(tester.widget<PrimaryButton>(find.byKey(const Key('card-next'))).onPressed, isNull);
  });

  testWidgets('each question says who sees it; marital status is locked; a change is saved with the card', (tester) async {
    final h = filledIn();
    await openProfile(tester, h);
    await tapKey(tester, 'section-card');

    expect(find.text('Always shown: it is what you are verified for.'), findsOneWidget);
    expect(find.byKey(const Key('rung-change')), findsNothing);
    await tapKey(tester, 'card-next');

    // Children: on the card by default; show it only after clear photos instead.
    expect(find.descendant(of: find.byKey(const Key('who-sees-children')), matching: find.text('Everyone who sees your card')), findsOneWidget);
    await tapKey(tester, 'rung-change');
    expect(find.text('Who sees this answer?'), findsOneWidget);
    await tapText(tester, 'After clear photos are shared');
    expect(find.descendant(of: find.byKey(const Key('who-sees-children')), matching: find.text('After clear photos are shared')), findsOneWidget);

    for (var i = 0; i < 5; i++) {
      await tapKey(tester, 'card-next');
    }
    await tapKey(tester, 'save-card');
    expect(h.api.rungs['children'], 2);
    expect(h.api.rungs['marital_status'], 0);
  });

  testWidgets('what matters most stops at five, and says why', (tester) async {
    final h = filledIn();
    await openProfile(tester, h);
    await tapKey(tester, 'section-card');
    for (var i = 0; i < 6; i++) {
      await tapKey(tester, 'card-next');
    }
    expect(find.text('What matters most (up to 5, optional)'), findsOneWidget);
    for (final v in ['no_drinking', 'vegetarian', 'same_city', 'wants_children']) {
      await tapKey(tester, 'opt-$v');
    }
    expect(find.byKey(const Key('limit')), findsOneWidget);
    expect(tester.widget<CheckboxListTile>(find.byKey(const Key('opt-accepts_my_children'))).enabled, isFalse);
    expect(tester.widget<CheckboxListTile>(find.byKey(const Key('opt-no_smoking'))).enabled, isTrue); // can still remove

    await tapKey(tester, 'opt-no_smoking');
    expect(find.byKey(const Key('limit')), findsNothing);
  });

  testWidgets('a rejected photo shows the reason, how to fix it, and an appeal', (tester) async {
    final h = Harness.onboarded();
    h.api.photos.add({'id': 'p1', 'position': 0, 'status': 'rejected', 'reasonCode': 'group_photo'});
    await openProfile(tester, h);
    expect(find.text('Needs a change'), findsOneWidget);
    await tapKey(tester, 'section-photos');

    expect(find.text('Not approved'), findsOneWidget);
    expect(find.text('Group photo: use a photo of just you.'), findsOneWidget);
    await tapKey(tester, 'photo-appeal-p1');
    expect(find.text('Appeal sent'), findsOneWidget);
  });

  testWidgets('a new photo shows on a preview first; Choose again sends nothing', (tester) async {
    final h = Harness.onboarded();
    await openProfile(tester, h);
    await tapKey(tester, 'section-photos');
    await tapKey(tester, 'add-photo');

    expect(find.text('Is it a good photo of you?'), findsOneWidget);
    expect(h.api.photos, isEmpty);
    await tapKey(tester, 'photo-retake');
    expect(h.picker.picks, 2);
    expect(h.api.photos, isEmpty);
    await tapKey(tester, 'photo-use');

    expect(find.text('Waiting for review'), findsOneWidget);
    expect(h.api.photos, hasLength(1));
  });

  testWidgets('deleting a photo asks first, in plain words', (tester) async {
    final h = filledIn();
    await openProfile(tester, h);
    await tapKey(tester, 'section-photos');
    await tapKey(tester, 'photo-delete-p1');

    expect(find.text('Delete this photo?'), findsOneWidget);
    expect(find.text('It is removed from your profile and deleted from our storage.'), findsOneWidget);
    await tapText(tester, 'Cancel');
    expect(h.api.photos, hasLength(1));

    await tapKey(tester, 'photo-delete-p1');
    await tester.tap(find.descendant(of: find.byType(ConfirmDialog), matching: find.text('Delete')));
    await tester.pumpAndSettle();
    expect(h.api.photos, isEmpty);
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
    expect(find.byKey(const Key('rung-marital_status')), findsNothing); // locked
    await tapKey(tester, 'rung-relocation');
    await tapText(tester, 'After name and phone are shared');
    await tapKey(tester, 'save-visibility');

    expect(h.api.rungs['relocation'], 3);
    expect(h.api.rungs.containsKey('marital_status'), isTrue);
  });

  testWidgets('details: city from the list and languages', (tester) async {
    final h = Harness.onboarded();
    await openProfile(tester, h);
    await tapKey(tester, 'section-details');
    await tapKey(tester, 'city');
    await tapText(tester, 'Visakhapatnam');
    expect(find.text('Visakhapatnam'), findsOneWidget);
    await tapKey(tester, 'lang-te');
    await tapKey(tester, 'save-details');

    expect(h.api.details['city'], 'visakhapatnam');
    expect(h.api.details['languages'], ['te']);
  });

  testWidgets('the hub says how much is filled in, and each part in words', (tester) async {
    final h = filledIn();
    h.api.oneLine = {'text': null, 'status': null, 'reasonCode': null};
    await openProfile(tester, h);

    expect(find.text('All required questions are answered.'), findsOneWidget);
    expect(find.text('3 of 4 parts filled in'), findsOneWidget);
    expect(find.text('Add the rest when you are ready.'), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('section-one-line')), matching: find.text('Not filled in yet')), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('section-photos')), matching: find.text('Done')), findsOneWidget);
  });

  testWidgets('a hub loading error offers Try again', (tester) async {
    final h = Harness.onboarded()..api.profileFailures = 1;
    await openProfile(tester, h);
    expect(find.byKey(const Key('retry')), findsOneWidget);
    await tapKey(tester, 'retry');
    expect(find.byKey(const Key('section-card')), findsOneWidget);
  });

  testWidgets('the preview shows what a match sees at each step of the ladder', (tester) async {
    final h = filledIn();
    await openProfile(tester, h);
    await tapKey(tester, 'open-preview');

    // Step 0: the card answers only; the photo is hidden; the rest is counted, not shown.
    expect(h.api.previewRungs, [0]);
    expect(find.text('Your marital status'), findsOneWidget);
    expect(find.text('Who do you live with now?'), findsNothing);
    expect(find.text('Photo appears when you both say yes'), findsOneWidget);
    expect(find.text('3 more answers are hidden at this step.'), findsOneWidget);
    expect(find.text('Varma'), findsNothing);

    Future<void> more() async {
      await tester.ensureVisible(find.byTooltip('One more: Steps shared'));
      await tester.tap(find.byTooltip('One more: Steps shared'));
      await tester.pumpAndSettle();
    }

    await more();
    expect(find.text('Blurred photo. It turns clear when you both agree.'), findsOneWidget);
    await more();
    await more();
    expect(find.text('Varma'), findsOneWidget); // family name from step 3
    expect(find.text('+91 90000 00005'), findsOneWidget);
    await more();
    expect(find.text('Who do you live with now?'), findsOneWidget);
    expect(find.text('Nothing is hidden at this step.'), findsOneWidget);
    expect(h.api.previewRungs, [0, 1, 2, 3, 4]);
  });

  testWidgets('the preview never says the photo appears later when there is no photo to show', (tester) async {
    final h = filledIn();
    h.api.photos.clear();
    await openProfile(tester, h);
    await tapKey(tester, 'open-preview');
    expect(find.text('Photo appears when you both say yes'), findsOneWidget); // step 0: true for everyone

    await tester.ensureVisible(find.byTooltip('One more: Steps shared'));
    await tester.tap(find.byTooltip('One more: Steps shared'));
    await tester.pumpAndSettle();
    expect(find.text('Photo appears when you both say yes'), findsNothing);
    expect(find.text('Blurred photo. It turns clear when you both agree.'), findsNothing);
  });
}
