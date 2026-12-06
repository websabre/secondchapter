// Slice F goldens (docs/ui/screens/F-requests.md): Requests received and sent, each status, answering and its
// confirmation, and the empty, error and more states, in English and Telugu, at 100% and 200% text, on a 412 x 915
// dp phone. Dates are fixed in the past so the pixels don't change from day to day.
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

Future<void> received(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  await tap(t, 'nav-requests');
}

Future<void> sent(WidgetTester t, Harness h) async {
  await received(t, h);
  await tap(t, 'tab-sent');
}

Reach then(Reach first, String key) => (t, h) async {
      await first(t, h);
      await tap(t, key);
    };

/// After an answer: back to the top, where the line about what happened is.
Reach answered(Reach first) => (t, h) async {
      await first(t, h);
      await t.ensureVisible(find.byKey(const Key('requests-notice')));
      await t.pumpAndSettle();
    };

/// Scrolls the card to the top of the view, so no control is left cut in half at the edge.
Reach scrolledTo(Reach first, String key) => (t, h) async {
      await first(t, h);
      await Scrollable.ensureVisible(t.element(find.byKey(Key(key))));
      await t.pumpAndSettle();
    };

Map<String, dynamic> request(String id, String name,
        {String kind = 'like', String direction = 'received', String status = 'seen', String? matchId, bool answered = false}) =>
    {
      'id': id, 'kind': kind, 'direction': direction, 'status': status,
      'sentAt': '2026-11-20T10:00:00Z', 'seenAt': status == 'sent' ? null : '2026-11-20T13:30:00Z',
      'respondedAt': answered ? '2026-11-21T09:15:00Z' : null, 'expiresAt': '2026-12-04T10:00:00Z', 'matchId': matchId,
      'other': FakeApi.profileCard('u-$id', name),
    };

Harness approved(Harness h) => h
  ..api.vStatus = 'approved'
  ..api.answerTime = '2026-11-22T08:00:00Z';

/// Lakshmi's inbox: one new interest, one number request, and two already answered.
Harness inbox(Harness h) => approved(h)
  ..api.receivedRequests.addAll([
    request('r1', 'Ravi', status: 'sent', matchId: 'm1'),
    request('r2', 'Kiran', kind: 'number_request', matchId: 'm2'),
    request('r3', 'Suresh', status: 'accepted', matchId: 'm3', answered: true),
    request('r4', 'Prakash', status: 'declined', answered: true),
  ]);

Harness outbox(Harness h) => approved(h)
  ..api.sentRequests.addAll([
    request('s1', 'Anitha', direction: 'sent'),
    request('s2', 'Ravi', kind: 'number_request', direction: 'sent', status: 'accepted', matchId: 'm1', answered: true),
    request('s3', 'Kamala', direction: 'sent', status: 'expired'),
    request('s4', 'Padma', direction: 'sent', status: 'withdrawn', answered: true),
  ]);

final screens = <String, (Harness Function(Harness), Reach)>{
  'f1-received': (inbox, received),
  'f1-received-answered': (inbox, scrolledTo(received, 'request-r4')),
  'f1-sent': (outbox, sent),
  'f1-sent-more': (outbox, scrolledTo(sent, 'request-s4')),
  'f1-accepted': (inbox, answered(then(received, 'accept-r1'))),
  'f1-decline-confirm': (inbox, then(received, 'decline-r2')),
  'f1-declined': (inbox, answered((t, h) async {
    await received(t, h);
    await tap(t, 'decline-r2');
    await tap(t, 'confirm-yes');
  })),
  'f1-already-answered': ((h) => inbox(h)..api.requestAlreadyAnswered = true, answered(then(received, 'accept-r1'))),
  'f1-empty': (approved, received),
  'f1-empty-sent': (approved, sent),
  'f1-error': ((h) => approved(h)..api.requestListFailures = 1, received),
  'f1-show-more': ((h) => inbox(h)..api.requestPageSize = 3, scrolledTo(received, 'requests-more')),
  'f1-from-update': (
    (h) => inbox(h)
      ..api.notifications.add({
        'id': 'n1', 'type': 'like_received', 'actorId': 'u-r1', 'targetType': 'request', 'targetId': 'r1',
        'createdAt': '2026-11-20T10:00:00Z', 'read': false,
      }),
    (t, h) async {
      await t.pumpWidget(h.app);
      await t.pumpAndSettle();
      await tap(t, 'open-notifications');
      await tap(t, 'notification-n1');
    }
  ),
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
