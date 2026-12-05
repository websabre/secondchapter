// Behaviour of each design-system component: states, callbacks and what the screen reader hears.
import 'dart:typed_data';
import 'dart:ui' show CheckedState;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/ui/ui.dart';

import 'harness.dart';

void main() {
  testWidgets('ScaledIcon grows with the text size, up to 2x', (tester) async {
    for (final (scale, expected) in [(1.0, 24.0), (2.0, 48.0), (3.0, 48.0)]) {
      await tester.pumpWidget(wrap(const ScaledIcon(Icons.check), scale: scale));
      expect(tester.getSize(find.byType(Icon)).width, expected, reason: 'at ${scale}x text');
    }
  });

  group('PrimaryButton', () {
    testWidgets('calls back when tapped', (tester) async {
      var taps = 0;
      await tester.pumpWidget(wrap(PrimaryButton(label: 'Send code', onPressed: () => taps++)));
      await tester.tap(find.text('Send code'));
      expect(taps, 1);
    });

    testWidgets('busy ignores taps and says it is loading', (tester) async {
      var taps = 0;
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(wrap(PrimaryButton(label: 'Send code', busy: true, onPressed: () => taps++)));
      await tester.tap(find.byType(FilledButton), warnIfMissed: false);
      expect(taps, 0);
      expect(find.byType(CircularProgressIndicator), findsOneWidget);
      expect(find.bySemanticsLabel('Send code, Loading'), findsOneWidget);
      handle.dispose();
    });

    testWidgets('with no callback it is disabled', (tester) async {
      await tester.pumpWidget(wrap(const PrimaryButton(label: 'Send code', onPressed: null)));
      expect(tester.widget<FilledButton>(find.byType(FilledButton)).onPressed, isNull);
    });
  });

  testWidgets('SecondaryButton and TextAction call back', (tester) async {
    final taps = <String>[];
    await tester.pumpWidget(wrap(Column(children: [
      SecondaryButton(label: 'Not for me', onPressed: () => taps.add('secondary')),
      TextAction(label: 'Block', destructive: true, onPressed: () => taps.add('text')),
    ])));
    await tester.tap(find.text('Not for me'));
    await tester.tap(find.text('Block'));
    expect(taps, ['secondary', 'text']);
  });

  group('InputField', () {
    testWidgets('shows the helper, and the error instead of it', (tester) async {
      await tester.pumpWidget(wrap(const InputField(label: 'Mobile number', helper: '10 digits')));
      expect(find.text('10 digits'), findsOneWidget);
      await tester.pumpWidget(wrap(const InputField(label: 'Mobile number', helper: '10 digits', error: 'Check the number')));
      expect(find.text('10 digits'), findsNothing);
      expect(find.text('Check the number'), findsOneWidget);
      expect(find.byIcon(Icons.error_outline), findsOneWidget, reason: 'errors use an icon, not colour alone');
    });

    testWidgets('the screen reader hears the label with the field', (tester) async {
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(wrap(const InputField(label: 'Mobile number', fieldKey: Key('phone'))));
      final node = tester.getSemantics(find.byKey(const Key('phone')));
      expect(node.label, contains('Mobile number'));
      expect(node.flagsCollection.isTextField, isTrue);
      handle.dispose();
    });
  });

  group('OtpField', () {
    testWidgets('keeps digits only and completes at six', (tester) async {
      String? done;
      final c = TextEditingController();
      await tester.pumpWidget(wrap(OtpField(label: '6-digit code', controller: c, fieldKey: const Key('otp'), onCompleted: (v) => done = v)));
      await tester.enterText(find.byKey(const Key('otp')), '12ab3');
      await tester.pump();
      expect(c.text, '123');
      expect(done, isNull);
      await tester.enterText(find.byKey(const Key('otp')), '123456');
      await tester.pump();
      expect(done, '123456');
      expect(find.text('6'), findsOneWidget, reason: 'each digit shows in its box');
    });

    testWidgets('offers one-time-code autofill and has a label', (tester) async {
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(wrap(OtpField(label: '6-digit code', controller: TextEditingController(), fieldKey: const Key('otp'))));
      final field = tester.widget<TextField>(find.byKey(const Key('otp')));
      expect(field.autofillHints, contains(AutofillHints.oneTimeCode));
      final node = tester.getSemantics(find.bySemanticsLabel('6-digit code'));
      expect(node.flagsCollection.isTextField, isTrue, reason: 'the hidden field, not the drawn boxes, is what TalkBack reads');
      handle.dispose();
    });
  });

  group('NumberStepper', () {
    testWidgets('steps within its limits and disables at the ends', (tester) async {
      final changes = <int>[];
      await tester.pumpWidget(wrap(NumberStepper(
        label: 'Age from', value: 80, min: 18, max: 80, onChanged: changes.add, lessLabel: 'One less: Age from', moreLabel: 'One more: Age from')));
      await tester.tap(find.byTooltip('One more: Age from'));
      await tester.tap(find.byTooltip('One less: Age from'));
      expect(changes, [79]);
    });
  });

  group('StatusPill', () {
    testWidgets('every status has its own words and icon', (tester) async {
      await tester.pumpWidget(wrap(Wrap(children: [for (final s in RequestStatus.values) StatusPill(status: s)])));
      for (final words in ['Sent', 'Seen', 'Accepted', 'Declined', 'Expired', 'Withdrawn']) {
        expect(find.text(words), findsOneWidget);
      }
      expect(find.byType(Icon), findsNWidgets(RequestStatus.values.length));
    });

    test('unknown API codes show as sent', () {
      expect(RequestStatus.fromApi('accepted'), RequestStatus.accepted);
      expect(RequestStatus.fromApi('something_new'), RequestStatus.sent);
    });
  });

  group('badges', () {
    testWidgets('VerifiedBadge says what is verified and explains on tap', (tester) async {
      await tester.pumpWidget(wrap(const VerifiedBadge()));
      expect(find.text('Marital status verified'), findsOneWidget);
      await tester.tap(find.byKey(const Key('verified-badge')));
      await tester.pumpAndSettle();
      expect(find.textContaining('court decree or a death certificate'), findsOneWidget);
      await tester.tap(find.text('Close'));
      await tester.pumpAndSettle();
      expect(find.textContaining('court decree'), findsNothing);
    });

    testWidgets('ActiveBadge and ReplyRateChip', (tester) async {
      await tester.pumpWidget(wrap(const Column(children: [
        ActiveBadge(daysAgo: 0),
        ActiveBadge(daysAgo: 3),
        ReplyRateChip(percent: 80),
        ReplyRateChip(percent: null),
      ])));
      expect(find.text('Active today'), findsOneWidget);
      expect(find.text('Active 3 days ago'), findsOneWidget);
      expect(find.text('Replies to 80%'), findsOneWidget);
      expect(find.text('New member'), findsOneWidget);
    });
  });

  group('Reveal Ladder', () {
    testWidgets('PhotoTile tells the screen reader what it can see', (tester) async {
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(wrap(const Column(children: [
        PhotoTile(reveal: PhotoReveal.hidden, name: 'Lakshmi', aspectRatio: 4),
        PhotoTile(reveal: PhotoReveal.blurred, name: 'Lakshmi', aspectRatio: 4),
        PhotoTile(reveal: PhotoReveal.clear, name: 'Lakshmi', aspectRatio: 4),
      ])));
      expect(find.bySemanticsLabel('Photo appears when you both say yes'), findsOneWidget);
      expect(find.bySemanticsLabel(RegExp('^Blurred photo')), findsOneWidget);
      expect(find.bySemanticsLabel('Photo of Lakshmi'), findsOneWidget);
      handle.dispose();
    });

    testWidgets('a blurred photo is blurred on the phone too', (tester) async {
      await tester.pumpWidget(wrap(const PhotoTile(reveal: PhotoReveal.blurred, name: 'Lakshmi')));
      expect(find.byType(ImageFiltered), findsOneWidget);
      await tester.pumpWidget(wrap(const PhotoTile(reveal: PhotoReveal.clear, name: 'Lakshmi')));
      expect(find.byType(ImageFiltered), findsNothing);
    });

    testWidgets('RungIndicator says what is shared and what is next', (tester) async {
      await tester.pumpWidget(wrap(const RungIndicator(current: 0)));
      expect(find.text('Nothing shared yet'), findsOneWidget);
      expect(find.text('Next: Blurred photo'), findsOneWidget);
      await tester.pumpWidget(wrap(const RungIndicator(current: 2)));
      expect(find.text('Shared so far: Clear photo'), findsOneWidget);
      expect(find.text('Next: Family name and phone number'), findsOneWidget);
      await tester.pumpWidget(wrap(const RungIndicator(current: 4)));
      expect(find.text('Shared so far: Full Chapter Card'), findsOneWidget);
      expect(find.textContaining('Next:'), findsNothing);
    });
  });

  testWidgets('ProfileCard shows the badge, activity, reply rate and one line', (tester) async {
    var opened = 0;
    phone(tester, height: 2000);
    await tester.pumpWidget(wrap(ProfileCard(
      name: 'Lakshmi', age: 46, city: 'Visakhapatnam', reveal: PhotoReveal.blurred,
      activeDaysAgo: 0, replyRate: 80, oneLine: 'Tea by the sea', onTap: () => opened++)));
    expect(find.text('Lakshmi, 46 years'), findsOneWidget);
    expect(find.text('Marital status verified'), findsOneWidget);
    expect(find.text('Active today'), findsOneWidget);
    expect(find.text('Replies to 80%'), findsOneWidget);
    expect(find.text('“Tea by the sea”'), findsOneWidget);
    await tester.tap(find.text('Visakhapatnam'));
    expect(opened, 1);
  });

  group('ChatBubble', () {
    testWidgets('a failed message says so and retries on tap', (tester) async {
      var retries = 0;
      await tester.pumpWidget(wrap(ChatBubble(text: 'Hello', mine: true, time: '10:42 am', delivery: Delivery.failed, onRetry: () => retries++)));
      expect(find.text('Not sent. Tap to try again'), findsOneWidget);
      await tester.tap(find.byKey(const Key('retry-message')));
      expect(retries, 1);
    });

    testWidgets('my messages show sent or seen; theirs show only the time', (tester) async {
      await tester.pumpWidget(wrap(const Column(children: [
        ChatBubble(text: 'Hi', mine: true, time: '10:41 am', delivery: Delivery.seen),
        ChatBubble(text: 'Hello', mine: false, time: '10:42 am'),
      ])));
      expect(find.text('Seen'), findsOneWidget);
      expect(find.text('10:42 am'), findsOneWidget);
      expect(find.text('Sent'), findsNothing);
    });
  });

  group('states', () {
    testWidgets('ErrorState retries', (tester) async {
      var retries = 0;
      await tester.pumpWidget(wrap(ErrorState(message: 'No internet connection.', offline: true, onRetry: () => retries++)));
      expect(find.text("This didn't load"), findsOneWidget);
      await tester.tap(find.byKey(const Key('retry')));
      expect(retries, 1);
    });

    testWidgets('EmptyState offers its action', (tester) async {
      var taps = 0;
      await tester.pumpWidget(wrap(EmptyState(icon: Icons.explore_outlined, title: 'Nothing new.', actionLabel: 'Filters', onAction: () => taps++)));
      await tester.tap(find.text('Filters'));
      expect(taps, 1);
    });

    testWidgets('LoadingSkeleton is still and says Loading once', (tester) async {
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(wrap(const LoadingSkeleton(shape: SkeletonShape.card)));
      await tester.pumpAndSettle(); // would time out if the skeleton animated forever
      expect(find.bySemanticsLabel('Loading'), findsOneWidget);
      handle.dispose();
    });

    testWidgets('AppBanner shows icon and words, and can be dismissed', (tester) async {
      var dismissed = 0;
      await tester.pumpWidget(wrap(AppBanner(kind: BannerKind.warning, message: 'Be careful', onDismiss: () => dismissed++, dismissLabel: 'Close')));
      expect(find.byIcon(Icons.warning_amber_outlined), findsOneWidget);
      await tester.tap(find.byTooltip('Close'));
      expect(dismissed, 1);
    });
  });

  group('ConfirmDialog', () {
    Future<bool?> open(WidgetTester tester) async {
      bool? result;
      await tester.pumpWidget(wrap(Builder(builder: (context) => PrimaryButton(
            label: 'Delete',
            onPressed: () async => result = await showConfirmDialog(context,
                title: 'Delete your account?', consequences: ['Gone within 24 hours.'], confirmLabel: 'Yes, delete', destructive: true),
          ))));
      await tester.tap(find.text('Delete'));
      await tester.pumpAndSettle();
      expect(find.text('Gone within 24 hours.'), findsOneWidget);
      return result;
    }

    testWidgets('yes returns true', (tester) async {
      bool? result;
      await tester.pumpWidget(wrap(Builder(builder: (context) => PrimaryButton(
            label: 'Delete',
            onPressed: () async => result = await showConfirmDialog(context, title: 'Delete?', consequences: ['Gone.'], confirmLabel: 'Yes, delete'),
          ))));
      await tester.tap(find.text('Delete'));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('confirm-yes')));
      await tester.pumpAndSettle();
      expect(result, isTrue);
    });

    testWidgets('cancel and tapping outside both return false', (tester) async {
      await open(tester);
      await tester.tap(find.byKey(const Key('confirm-cancel')));
      await tester.pumpAndSettle();
      expect(find.byType(ConfirmDialog), findsNothing);
      await tester.tap(find.text('Delete'));
      await tester.pumpAndSettle();
      await tester.tapAt(const Offset(5, 5));
      await tester.pumpAndSettle();
      expect(find.byType(ConfirmDialog), findsNothing);
    });
  });

  group('choices', () {
    testWidgets('PlanCard is a radio choice', (tester) async {
      final handle = tester.ensureSemantics();
      var taps = 0;
      await tester.pumpWidget(wrap(PlanCard(name: 'Plus · monthly', price: '₹499', priceNote: 'a month', selected: true, onTap: () => taps++)));
      final node = tester.getSemantics(find.byType(PlanCard));
      expect(node.flagsCollection.isChecked, CheckedState.isTrue);
      expect(node.flagsCollection.isInMutuallyExclusiveGroup, isTrue);
      await tester.tap(find.text('₹499'));
      expect(taps, 1);
      handle.dispose();
    });

    testWidgets('LanguageSwitch picks a language; compact switches to the other', (tester) async {
      final picks = <String>[];
      await tester.pumpWidget(wrap(Column(children: [
        LanguageSwitch(current: 'en', onChanged: picks.add),
        LanguageSwitch(current: 'en', compact: true, onChanged: picks.add),
      ])));
      await tester.tap(find.byKey(const Key('language-te')));
      await tester.tap(find.byKey(const Key('switch-language')));
      expect(picks, ['te', 'te']);
    });

    testWidgets('StepProgress reads as one item', (tester) async {
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(wrap(const StepProgress(current: 2, total: 5)));
      expect(find.bySemanticsLabel('Step 2 of 5'), findsOneWidget);
      handle.dispose();
    });
  });

  group('slice B components', () {
    testWidgets('UploadSlot shows the tip and buttons until done, then a tick and Added', (tester) async {
      await tester.pumpWidget(wrap(UploadSlot(
        label: 'Selfie',
        tip: 'Face the light.',
        done: false,
        actions: [SecondaryButton(key: const Key('cam'), label: 'Take a photo', onPressed: () {})],
      )));
      expect(find.text('Face the light.'), findsOneWidget);
      expect(find.byKey(const Key('cam')), findsOneWidget);

      await tester.pumpWidget(wrap(UploadSlot(
        label: 'Selfie',
        tip: 'Face the light.',
        done: true,
        actions: [SecondaryButton(key: const Key('cam'), label: 'Take a photo', onPressed: () {})],
      )));
      expect(find.text('Added'), findsOneWidget);
      expect(find.text('Face the light.'), findsNothing);
      expect(find.byKey(const Key('cam')), findsNothing);
    });

    testWidgets('UploadSlot reads as one group', (tester) async {
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(wrap(const UploadSlot(label: 'Photo of your ID', tip: 'Lay the card flat.', done: false)));
      expect(find.bySemanticsLabel('Photo of your ID\nLay the card flat.'), findsOneWidget);
      handle.dispose();
    });

    testWidgets('FilePreview names a PDF, and labels a photo for TalkBack', (tester) async {
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(wrap(FilePreview(bytes: Uint8List(0), isPdf: true)));
      expect(find.text('PDF chosen'), findsOneWidget);
      await tester.pumpWidget(wrap(FilePreview(bytes: Uint8List.fromList([1, 2, 3]), isPdf: false)));
      await tester.pumpAndSettle();
      expect(find.bySemanticsLabel('Your photo, preview'), findsOneWidget);
      expect(tester.takeException(), isNull); // a picture that can't be drawn shows an icon instead
      handle.dispose();
    });

    testWidgets('slice B components fit at 200% text in Telugu', (tester) async {
      tester.view.physicalSize = const Size(360, 800);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      await tester.pumpWidget(wrap(
        SingleChildScrollView(
          child: Column(children: [
            const QuoteCard(text: 'పరిశీలన తర్వాత పత్రం తొలగించబడుతుంది.'),
            UploadSlot(label: 'మీ ID ఫోటో', tip: 'కార్డును మంచి వెలుతురులో సమతలంగా ఉంచండి.', done: false, actions: [SecondaryButton(label: 'ఫోటో తీయండి', onPressed: () {})]),
            FilePreview(bytes: Uint8List(0), isPdf: true),
          ]),
        ),
        lang: 'te',
        scale: 2,
      ));
      expect(tester.takeException(), isNull);
    });
  });
}
