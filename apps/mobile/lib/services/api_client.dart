import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:http_parser/http_parser.dart' show MediaType;

/// An API error with the stable code the server sends (see ApiErrors on the server).
class ApiException implements Exception {
  ApiException(this.status, this.code, [this.data = const {}]);

  /// 0 when the server could not be reached.
  final int status;
  final String code;
  final Map<String, dynamic> data;

  bool get isNetwork => status == 0;

  int? intField(String name) => data[name] is int ? data[name] as int : null;

  @override
  String toString() => 'ApiException($status, $code)';
}

/// Holds the access token in memory and asks for a fresh one (once) when the server says it expired.
typedef TokenRefresher = Future<bool> Function();

class ApiClient {
  ApiClient({required this.baseUrl, http.Client? client}) : _http = client ?? http.Client();

  final String baseUrl;
  final http.Client _http;
  String? accessToken;
  TokenRefresher? onUnauthorized;

  Future<Map<String, dynamic>> get(String path, {bool auth = true}) => _send('GET', path, null, auth);

  /// GET for endpoints that return a JSON array.
  Future<List<dynamic>> getList(String path, {bool auth = true}) async => (await _send('GET', path, null, auth))['items'] as List<dynamic>;
  Future<Map<String, dynamic>> post(String path, Object? body, {bool auth = true, Map<String, String>? headers}) =>
      _send('POST', path, body, auth, headers: headers);
  Future<Map<String, dynamic>> put(String path, Object? body, {bool auth = true}) => _send('PUT', path, body, auth);
  Future<Map<String, dynamic>> delete(String path, {bool auth = true}) => _send('DELETE', path, null, auth);

  /// multipart/form-data upload with one file field named "file".
  Future<Map<String, dynamic>> upload(String path, Map<String, String> fields, List<int> bytes, String contentType,
      {bool retried = false}) async {
    final request = http.MultipartRequest('POST', Uri.parse('$baseUrl$path'))
      ..headers['Accept'] = 'application/json'
      ..fields.addAll(fields)
      ..files.add(http.MultipartFile.fromBytes('file', bytes, filename: 'upload', contentType: _mediaType(contentType)));
    if (accessToken != null) request.headers['Authorization'] = 'Bearer $accessToken';

    http.Response response;
    try {
      response = await http.Response.fromStream(await _http.send(request).timeout(const Duration(seconds: 90)));
    } on Exception {
      throw ApiException(0, 'network');
    }
    if (response.statusCode == 401 && !retried && onUnauthorized != null && await onUnauthorized!()) {
      return upload(path, fields, bytes, contentType, retried: true);
    }
    final decoded = response.body.isEmpty ? <String, dynamic>{} : _tryJson(response.body);
    if (response.statusCode >= 200 && response.statusCode < 300) return decoded;
    throw ApiException(response.statusCode, decoded['code'] as String? ?? 'http_${response.statusCode}', decoded);
  }

  static MediaType _mediaType(String value) {
    final parts = value.split('/');
    return MediaType(parts[0], parts[1]);
  }

  Future<Map<String, dynamic>> _send(String method, String path, Object? body, bool auth,
      {bool retried = false, Map<String, String>? headers}) async {
    final request = http.Request(method, Uri.parse('$baseUrl$path'))
      ..headers['Accept'] = 'application/json';
    if (headers != null) request.headers.addAll(headers);
    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }
    if (auth && accessToken != null) {
      request.headers['Authorization'] = 'Bearer $accessToken';
    }

    http.Response response;
    try {
      response = await http.Response.fromStream(await _http.send(request).timeout(const Duration(seconds: 20)));
    } on Exception {
      throw ApiException(0, 'network');
    }

    if (response.statusCode == 401 && auth && !retried && onUnauthorized != null && await onUnauthorized!()) {
      return _send(method, path, body, auth, retried: true, headers: headers);
    }

    final decoded = response.body.isEmpty ? <String, dynamic>{} : _tryJson(response.body);
    if (response.statusCode >= 200 && response.statusCode < 300) {
      return decoded;
    }
    throw ApiException(response.statusCode, decoded['code'] as String? ?? 'http_${response.statusCode}', decoded);
  }

  static Map<String, dynamic> _tryJson(String body) {
    try {
      final value = jsonDecode(body);
      if (value is List<dynamic>) return {'items': value};
      return value is Map<String, dynamic> ? value : <String, dynamic>{};
    } on FormatException {
      return <String, dynamic>{};
    }
  }
}
