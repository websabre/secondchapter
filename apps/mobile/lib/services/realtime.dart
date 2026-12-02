import 'dart:async';

import 'package:signalr_netcore/signalr_client.dart';

/// A server push: "message", "seen" or "notification", with its JSON payload.
class RealtimeEvent {
  RealtimeEvent(this.name, this.data);

  final String name;
  final Map<String, dynamic> data;
}

/// Live updates from /v1/hubs/chat (SignalR). Behind an interface so screens can be tested.
abstract class Realtime {
  Stream<RealtimeEvent> get events;
  Future<void> connect(String baseUrl, Future<String> Function() token);
  Future<void> disconnect();
}

class SignalRRealtime implements Realtime {
  final _events = StreamController<RealtimeEvent>.broadcast();
  HubConnection? _hub;

  @override
  Stream<RealtimeEvent> get events => _events.stream;

  @override
  Future<void> connect(String baseUrl, Future<String> Function() token) async {
    if (_hub != null) return;
    final hub = HubConnectionBuilder()
        .withUrl('$baseUrl/v1/hubs/chat', options: HttpConnectionOptions(accessTokenFactory: token))
        .withAutomaticReconnect()
        .build();
    for (final name in ['message', 'seen', 'notification']) {
      hub.on(name, (args) {
        final payload = args != null && args.isNotEmpty && args.first is Map ? Map<String, dynamic>.from(args.first as Map) : <String, dynamic>{};
        _events.add(RealtimeEvent(name, payload));
      });
    }
    _hub = hub;
    try {
      await hub.start();
    } on Exception {
      // Offline or server busy: screens still load data with normal requests and retry on open.
    }
  }

  @override
  Future<void> disconnect() async {
    await _hub?.stop();
    _hub = null;
  }
}

class FakeRealtime implements Realtime {
  final controller = StreamController<RealtimeEvent>.broadcast();
  int connects = 0;

  @override
  Stream<RealtimeEvent> get events => controller.stream;

  @override
  Future<void> connect(String baseUrl, Future<String> Function() token) async => connects++;

  @override
  Future<void> disconnect() async {}

  void push(String name, Map<String, dynamic> data) => controller.add(RealtimeEvent(name, data));
}
