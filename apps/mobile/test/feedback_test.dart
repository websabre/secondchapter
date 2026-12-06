import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

void main() {
  Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

  testWidgets('no prompt until the server says it is time', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    expect(h.api.requests, contains('GET /v1/feedback/prompt'));
    expect(find.text('A quick question'), findsNothing);
  });

  testWidgets('the prompt asks once; Not now is remembered', (tester) async {
    final h = verified()..api.feedbackShow = true;
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    expect(find.text('A quick question'), findsOneWidget);
    await tapKey(tester, 'feedback-later');
    expect(h.api.feedbackDismissed, 1);
    expect(h.api.feedbackSent, isEmpty);
    expect(find.text('A quick question'), findsNothing);
  });

  testWidgets('answering the prompt sends a rating with its context, anonymous by default', (tester) async {
    final h = verified()
      ..api.feedbackShow = true
      ..api.feedbackContext = 'after_first_match';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'feedback-yes');
    expect(find.text('How is Second Chapter for you?'), findsOneWidget);

    await tapKey(tester, 'feedback-send');
    expect(find.text('Choose one answer first.'), findsOneWidget);
    expect(h.api.feedbackSent, isEmpty);

    await tapKey(tester, 'rating-4');
    await tester.enterText(find.byKey(const Key('feedback-text')), '  More matches in Vizag please. ');
    await tapKey(tester, 'feedback-send');
    expect(h.api.feedbackSent.single, {'rating': 4, 'text': 'More matches in Vizag please.', 'context': 'after_first_match', 'contactMe': false});
    expect(h.api.feedbackDismissed, 0);
    expect(find.text('Thank you. We read every answer.'), findsOneWidget);
  });

  testWidgets('feedback can be sent from the Me tab at any time, with contact opt-in, in Telugu', (tester) async {
    final h = verified()..settings.lang = 'te'..api.language = 'te';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    await tapKey(tester, 'open-feedback');
    expect(find.text('చాలా బాగుంది'), findsOneWidget);
    await tapKey(tester, 'rating-5');
    await tapKey(tester, 'feedback-contact');
    await tapKey(tester, 'feedback-send');
    expect(h.api.feedbackSent.single['contactMe'], isTrue);
    expect(h.api.feedbackSent.single['context'], 'general');
    expect(h.api.feedbackSent.single['text'], isNull);
  });
}
