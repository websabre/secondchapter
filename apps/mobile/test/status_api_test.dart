import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:second_chapter/api/status_api.dart';

void main() {
  test('parses a successful status', () async {
    final api = StatusApi(
      baseUrl: 'http://api.test',
      client: MockClient((_) async => http.Response(
            jsonEncode({'status': 'ok', 'service': 's', 'version': '1.2.3', 'environment': 'staging', 'serverTime': 'x'}),
            200,
          )),
    );

    final status = await api.fetch();

    expect(status?.status, 'ok');
    expect(status?.version, '1.2.3');
    expect(status?.environment, 'staging');
  });

  test('returns null for a server error', () async {
    final api = StatusApi(baseUrl: 'http://api.test', client: MockClient((_) async => http.Response('', 500)));
    expect(await api.fetch(), isNull);
  });

  test('returns null when the network fails', () async {
    final api = StatusApi(
      baseUrl: 'http://api.test',
      client: MockClient((_) async => throw http.ClientException('offline')),
    );
    expect(await api.fetch(), isNull);
  });

  test('returns null for malformed JSON', () async {
    final api = StatusApi(baseUrl: 'http://api.test', client: MockClient((_) async => http.Response('not json', 200)));
    expect(await api.fetch(), isNull);
  });
}
