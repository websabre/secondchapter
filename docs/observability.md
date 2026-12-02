# Logging, errors and health

## Logs

- Serilog writes JSON to stdout (`RenderedCompactJsonFormatter`), and Docker or Coolify collects it. Loki,
  Grafana or Uptime Kuma come with production (M1) and hardening (M8).
- Every event carries `service`, `environment`, `version`, `TraceId` and `SpanId`.
- Request logs record method, path, status and duration. They never record query strings or bodies.
  Health-check requests are logged at Verbose level, so they don't flood the logs.
- **Never log** phone numbers, OTP codes, tokens, document content, chat text, or anything about caste,
  immigration status or health.

## Sentry (hosted, EU region)

- Sentry is enabled when `Sentry__Dsn` is set. With no DSN it is off, as in local development and tests.
- `SendDefaultPii = false`, and request bodies are never captured (`MaxRequestBodySize = None`).
- `SentryScrubbing` runs on every event and breadcrumb before it leaves the process. It:
  - drops the request body, query string, cookies, user and server name;
  - removes the `Authorization`, `Cookie`, `X-Internal-Key` and client-IP headers;
  - scrubs the message, exception values, URL, extras and breadcrumb data with `PiiScrubber`, which
    replaces Indian and international phone numbers, JWTs, bearer tokens, `key=value` secrets
    (`otp`, `token`, `password` and so on), email addresses and IP addresses;
  - keeps only primitive values among non-string extras.
- Unit tests (`PiiScrubberTests`, `SentryScrubbingTests`) cover each rule.
- Error-level log events also go to Sentry, and lower levels become breadcrumbs. Both pass through the
  same scrubbing.
- TODO(M2): Sentry for Flutter, configured the same way (`sendDefaultPii: false` plus a `beforeSend`
  scrubber), once the DSNs exist.
- Fallback: GlitchTip accepts the same DSN format, so switching needs only a configuration change.

## Health endpoints

| Endpoint | Meaning | Used by |
| --- | --- | --- |
| `GET /health/live` | Process is up (checks no dependencies) | Docker `HEALTHCHECK`, uptime monitor |
| `GET /health/ready` | Postgres and Redis/Valkey answer (API); Postgres (admin) | Smoke test, alerts |
| `GET /v1/status` | Service, version, environment, server time | Mobile hello screen, deploy verification |

The health responses list each check's status only, never exception text, because that can contain
hostnames or connection strings.

## Alerts (planned)

OTP failures (M2), payment failures (M7), Hangfire queue backlog, and disk usage above 80%. These are wired
in M8 on top of Prometheus or Uptime Kuma.
