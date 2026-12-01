import 'dart:convert';

import 'package:http/http.dart' as http;

/// Response of GET /v1/status (see packages/contracts/openapi/v1.json).
class ServerStatus {
  const ServerStatus({required this.status, required this.version, required this.environment});

  factory ServerStatus.fromJson(Map<String, dynamic> json) => ServerStatus(
        status: json['status'] as String,
        version: json['version'] as String,
        environment: json['environment'] as String,
      );

  final String status;
  final String version;
  final String environment;
}

/// Calls the public status endpoint. Returns null when the server can't be reached or answers badly,
/// so the screen can show one plain message instead of technical errors.
class StatusApi {
  StatusApi({required this.baseUrl, http.Client? client}) : _client = client ?? http.Client();

  final String baseUrl;
  final http.Client _client;

  Future<ServerStatus?> fetch() async {
    try {
      final response = await _client
          .get(Uri.parse('$baseUrl/v1/status'), headers: {'Accept': 'application/json'})
          .timeout(const Duration(seconds: 8));
      if (response.statusCode != 200) return null;
      return ServerStatus.fromJson(jsonDecode(response.body) as Map<String, dynamic>);
    } on Exception {
      return null;
    }
  }
}
