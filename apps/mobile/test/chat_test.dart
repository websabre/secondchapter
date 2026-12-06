// Slice G (docs/ui/screens/G-chat.md): the conversation. Sending, offline retry with the same clientKey, refusals
// that keep your text, warnings with Report, days, earlier messages, report or block, and the states.
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

Map<String, dynamic> msg(String id, String text, String sentAt, {bool mine = false, String? warning, bool seen = false}) => {
      'id': id, 'senderId': mine ? 'm-1' : 'u2', 'mine': mine, 'text': text, 'sentAt': sentAt,
      'seenAt': seen ? sentAt : null, 'status': seen ? 'seen' : 'sent', 'warning': warning,
    };

Future<void> openChat(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await tapKey(tester, 'nav-matches');
  await tapKey(tester, 'match-m1');
  await tapKey(tester, 'open-chat');
}

Future<void> write(WidgetTester tester, String text) async {
  await tester.enterText(find.byKey(const Key('chat-input')), text);
  await tester.pump();
}

String boxText(WidgetTester tester) => tester.widget<TextField>(find.byKey(const Key('chat-input'))).controller!.text;

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  testWidgets('my message shows at once as Sending…, then Sent', (tester) async {
    final h = verified()..api.sendDelay = const Duration(seconds: 1);
    await openChat(tester, h);
    await write(tester, 'Namaste');
    await tester.tap(find.byKey(const Key('chat-send')));
    await tester.pump();
    expect(find.text('Namaste'), findsOneWidget);
    expect(find.text('Sending…'), findsOneWidget);
    expect(boxText(tester), isEmpty);
    await tester.pump(const Duration(seconds: 1));
    await tester.pumpAndSettle();
    expect(find.text('Sending…'), findsNothing);
    expect(find.text('Sent'), findsOneWidget);
  });

  testWidgets('offline: Not sent. Tap to try again, and the retry is the same message', (tester) async {
    final h = verified()..api.sendOffline = 1;
    await openChat(tester, h);
    await write(tester, 'Are you free on Sunday?');
    await tapKey(tester, 'chat-send');

    expect(find.text('Are you free on Sunday?'), findsOneWidget);
    expect(find.text('Not sent. Tap to try again'), findsOneWidget);
    expect(h.api.messages, isEmpty);

    await tapKey(tester, 'retry-message');
    expect(find.text('Not sent. Tap to try again'), findsNothing);
    expect(find.text('Sent'), findsOneWidget);
    expect(h.api.messages, hasLength(1));
    expect(h.api.sentClientKeys, hasLength(2));
    expect(h.api.sentClientKeys.toSet(), hasLength(1)); // the same clientKey: it can't arrive twice
  });

  testWidgets('a refused message says why and puts the text back in the box', (tester) async {
    final h = verified();
    await openChat(tester, h);
    await write(tester, 'my upi is ravi@okaxis');
    await tapKey(tester, 'chat-send');

    expect(find.byKey(const Key('chat-notice')), findsOneWidget);
    expect(find.textContaining('Your message is still in the box'), findsOneWidget);
    expect(boxText(tester), 'my upi is ravi@okaxis');
    expect(find.text('Sending…'), findsNothing);
    expect(find.text('Not sent. Tap to try again'), findsNothing);
  });

  testWidgets('a flagged message has a warning above it, with Report', (tester) async {
    final h = verified()..api.messages.add(msg('in2', 'Invest in crypto, double returns', '2026-12-02T10:00:00Z', warning: 'be_careful'));
    await openChat(tester, h);
    expect(find.text('This message mentions money or investments. Never send money to someone you met here.'), findsOneWidget);
    await tester.tap(find.descendant(of: find.byKey(const Key('warning-in2')), matching: find.text('Report')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('report-send')), findsOneWidget); // the report sheet
  });

  testWidgets('messages are grouped by day, each with its time', (tester) async {
    final now = DateTime.now();
    final today = now.copyWith(hour: 9, minute: 5).toUtc().toIso8601String();
    final yesterday = now.subtract(const Duration(days: 1)).copyWith(hour: 18, minute: 30).toUtc().toIso8601String();
    final h = verified()
      ..api.messages.addAll([
        msg('a', 'See you then', today, mine: true, seen: true),
        msg('b', 'Good morning', today),
        msg('c', 'Good night', yesterday),
      ]);
    await openChat(tester, h);
    expect(find.text('Today'), findsOneWidget);
    expect(find.text('Yesterday'), findsOneWidget);
    expect(find.text('9:05 AM'), findsNWidgets(2));
    expect(find.text('Seen'), findsOneWidget);
    // Yesterday's line sits above yesterday's message, today's above today's.
    expect(tester.getTopLeft(find.text('Yesterday')).dy, lessThan(tester.getTopLeft(find.text('Good night')).dy));
    expect(tester.getTopLeft(find.text('Good night')).dy, lessThan(tester.getTopLeft(find.text('Today')).dy));
    expect(tester.getTopLeft(find.text('Today')).dy, lessThan(tester.getTopLeft(find.text('Good morning')).dy));
  });

  testWidgets('Show earlier messages asks for the ones before the oldest shown', (tester) async {
    final h = verified();
    for (var i = 0; i < 50; i++) {
      h.api.messages.add(msg('n$i', 'Message $i', DateTime.utc(2026, 12, 2, 10).subtract(Duration(minutes: i)).toIso8601String()));
    }
    h.api.olderMessages.add(msg('old', 'The very first hello', '2026-11-30T10:00:00Z'));
    await openChat(tester, h);
    await tester.dragUntilVisible(find.byKey(const Key('chat-earlier')), find.byType(ListView).last, const Offset(0, 500));
    await tapKey(tester, 'chat-earlier');
    expect(h.api.beforeAsked.single, h.api.messages.last['sentAt']);
    expect(find.text('The very first hello'), findsOneWidget);
    expect(find.byKey(const Key('chat-earlier')), findsNothing);
  });

  testWidgets('Report or block: Report opens the report sheet', (tester) async {
    final h = verified();
    await openChat(tester, h);
    await tapKey(tester, 'chat-safety');
    expect(find.text('Keep yourself safe'), findsOneWidget);
    await tapKey(tester, 'chat-report');
    expect(find.byKey(const Key('report-send')), findsOneWidget);
  });

  testWidgets('Report or block: Block asks first, then returns to the tabs', (tester) async {
    final h = verified();
    await openChat(tester, h);
    await tapKey(tester, 'chat-safety');
    await tapKey(tester, 'chat-block');
    expect(find.text('Block Ravi?'), findsOneWidget);
    await tapKey(tester, 'confirm-cancel');
    expect(find.byKey(const Key('chat-input')), findsOneWidget);
    expect(h.api.blocked, isEmpty);

    await tapKey(tester, 'chat-safety');
    await tapKey(tester, 'chat-block');
    await tapKey(tester, 'block-yes');
    expect(h.api.blocked, ['u2']);
    expect(find.byKey(const Key('chat-input')), findsNothing);
    expect(find.byKey(const Key('nav-matches')), findsOneWidget);
  });

  testWidgets('empty says hello; an error offers Try again; an ended match closes the box', (tester) async {
    final h = verified()..api.messageListFailures = 1;
    await openChat(tester, h);
    expect(find.byKey(const Key('retry')), findsOneWidget);
    await tapKey(tester, 'retry');
    expect(find.byKey(const Key('chat-empty')), findsOneWidget);
    expect(find.byKey(const Key('safety-tip')), findsOneWidget);

    h.api.chatEnded = true;
    await write(tester, 'Hello?');
    await tapKey(tester, 'chat-send');
    expect(find.text('This match has ended'), findsOneWidget);
    expect(find.byKey(const Key('chat-input')), findsNothing);
  });

  testWidgets('at 200% text, Send moves under the box', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 2.0;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    final h = verified();
    await openChat(tester, h);
    expect(tester.getTopLeft(find.byKey(const Key('chat-send'))).dy, greaterThan(tester.getBottomLeft(find.byKey(const Key('chat-input'))).dy));
  });
}
