// Slice G goldens (docs/ui/screens/G-chat.md): the conversation and its banners, a message not sent, a refusal, the
// Report or block sheet, and the empty, error, ended and earlier states, in English and Telugu, at 100% and 200%
// text, on a 412 x 915 dp phone. Messages are dated in the past so the pixels don't change from day to day.
// Update: flutter test --update-goldens test/ui/screens
@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/services/secure_window.dart';

import '../../support/fake_api.dart';

typedef Reach = Future<void> Function(WidgetTester tester, Harness h);

Future<void> tap(WidgetTester t, String key) async {
  await t.ensureVisible(find.byKey(Key(key)));
  await t.tap(find.byKey(Key(key)));
  await t.pumpAndSettle();
}

Future<void> chat(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  await tap(t, 'nav-matches');
  await tap(t, 'match-m1');
  await tap(t, 'open-chat');
}

Reach sending(String text) => (t, h) async {
      await chat(t, h);
      await t.enterText(find.byKey(const Key('chat-input')), text);
      await t.pump();
      await tap(t, 'chat-send');
    };

Reach then(Reach first, String key) => (t, h) async {
      await first(t, h);
      await tap(t, key);
    };

Map<String, dynamic> msg(String id, String text, String sentAt, {bool mine = false, String? warning, bool seen = false}) => {
      'id': id, 'senderId': mine ? 'm-1' : 'u2', 'mine': mine, 'text': text, 'sentAt': sentAt,
      'seenAt': seen ? sentAt : null, 'status': seen ? 'seen' : 'sent', 'warning': warning,
    };

Harness approved(Harness h) => h..api.vStatus = 'approved';

/// Two days of a gentle conversation with Ravi, newest first.
Harness talking(Harness h) => approved(h)
  ..api.messages.addAll([
    msg('m5', 'Yes, near the metro station. Would you like to talk a little more here first?', '2026-11-21T10:40:00Z'),
    msg('m4', 'Do you live close to Ameerpet?', '2026-11-21T10:32:00Z', mine: true, seen: true),
    msg('m3', 'Good morning. My son finished his exams yesterday, so the house is quiet today.', '2026-11-21T04:05:00Z'),
    msg('m2', 'Thank you. I liked your one line too.', '2026-11-20T15:10:00Z', mine: true, seen: true),
    msg('m1', 'Namaste. I liked what you wrote about your garden.', '2026-11-20T14:55:00Z'),
  ]);

Harness flagged(Harness h) => approved(h)
  ..api.messages.addAll([
    msg('w2', 'My friend doubled his money in two weeks. I can show you how to invest.', '2026-11-21T10:40:00Z', warning: 'be_careful'),
    msg('w1', 'Namaste. How was your day?', '2026-11-21T10:30:00Z'),
  ]);

Harness long(Harness h) {
  approved(h);
  for (var i = 0; i < 50; i++) {
    h.api.messages.add(msg('n$i', i.isEven ? 'Namaste, how was your day?' : 'Good, thank you. And yours?',
        DateTime.utc(2026, 11, 21, 12).subtract(Duration(minutes: 7 * i)).toIso8601String(), mine: i.isOdd, seen: true));
  }
  return h;
}

final screens = <String, (Harness Function(Harness), Reach)>{
  'g1-chat': (talking, chat),
  'g1-chat-warning': (flagged, chat),
  'g1-not-sent': ((h) => talking(h)..api.sendOffline = 1, sending('Are you free on Sunday afternoon?')),
  'g1-refused': (talking, sending('My UPI is lakshmi@okaxis')),
  'g1-empty': (approved, chat),
  'g1-error': ((h) => approved(h)..api.messageListFailures = 1, chat),
  'g1-ended': ((h) => talking(h)..api.chatEnded = true, sending('Hello?')),
  'g1-earlier': (long, (t, h) async {
    await chat(t, h);
    await t.dragUntilVisible(find.byKey(const Key('chat-earlier')), find.byType(ListView).last, const Offset(0, 500));
    await t.pumpAndSettle();
  }),
  'g2-safety-sheet': (talking, then(chat, 'chat-safety')),
  'g2-block-confirm': (talking, (t, h) async {
    await chat(t, h);
    await tap(t, 'chat-safety');
    await tap(t, 'chat-block');
  }),
};

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  for (final MapEntry(key: name, value: (setup, reach)) in screens.entries) {
    for (final lang in ['en', 'te']) {
      for (final scale in [1.0, 2.0]) {
        final pct = (scale * 100).round();
        testWidgets('$name ($lang, $pct% text)', (tester) async {
          tester.view.physicalSize = const Size(412, 915);
          tester.view.devicePixelRatio = 1;
          tester.platformDispatcher.textScaleFactorTestValue = scale;
          addTearDown(tester.view.reset);
          addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
          final h = setup(Harness.onboarded()..settings.lang = lang);
          await reach(tester, h);
          expect(tester.takeException(), isNull);
          await expectLater(find.byType(SecondChapterApp), matchesGoldenFile('goldens/$name.$lang.$pct.png'));
        });
      }
    }
  }
}
