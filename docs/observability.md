# Logging, errors and health

## Logs

- Serilog writes JSON to stdout (`RenderedCompactJsonFormatter`), and Docker (locally) or Railway collects it. Loki,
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
| `GET /v1/status` | Service, version, environment, server time; `minAppVersion`, `maintenance`, `maintenanceUntil` for the app | Mobile hello screen, deploy verification |

The health responses list each check's status only, never exception text, because that can contain
hostnames or connection strings.

## Alerts (M9)

The API checks for problems itself and posts to one webhook (`Alerts__WebhookUrl`). Slack, Google Chat and
Discord incoming webhooks all accept the body, which is `{"text": ..., "content": ...}`. Every alert starts
with the environment name (`Alerts__Environment`). The `alerts` Hangfire job runs every 5 minutes. An alert
with the same key is sent at most once every `RepeatAfterMinutes` (60), and this is de-duplicated in Valkey.

| Alert | Fires when (defaults, `Alerts:*`) |
| --- | --- |
| OTP failures | Over the last 15 minutes, at least 5 failed sends (`OtpFailuresMin`) and at least 20% of sends failed (`OtpFailureRate`) |
| Payment failures | 5 or more failed payments in 15 minutes (`PaymentFailuresMin`) |
| Webhook rejections | 5 or more rejected Razorpay webhooks in 15 minutes (`WebhookRejectionsMin`): a wrong secret or someone probing |
| Job backlog | Hangfire enqueued jobs over 100 (`JobBacklogMax`), or any failed job |
| Disk | Any path in `DiskPaths` is over 80% full (`DiskPercentMax`) |
| Verification waiting | A submitted case has been waiting more than 48 hours (`VerificationWaitHoursMax`) |
| Reports overdue | A report is past its 24-hour deadline |

- The counters are 5-minute buckets in Valkey (`ops:{name}:{bucket}`), kept for 3 hours. They hold counts
  only: never a phone number, member id or amount.
- **Test it.** Admin console, Operations, "Send test alert". This calls `POST /admin/v1/ops/test-alert`
  (admin role, audited as `ops.test_alert`) and bypasses de-duplication. If the webhook fails, the console
  shows `alert_failed`.
- When no webhook is configured in Development or Testing, alerts are only recorded in memory. Outside those
  environments the webhook is required. If it is missing, alerts are logged as errors so they still reach
  Sentry.
- **Uptime.** The in-app checks cannot report that the API itself is down. Point an external uptime monitor
  (Uptime Kuma on a separate small machine, or a hosted free tier) at `/health/ready` with the same channel.
  See `docs/deploy.md`.

## Daily health report (M9)

`daily-health-report` runs at 02:30 UTC (08:00 IST). It stores one row in `health_reports` (jsonb counts) and
posts a short summary to the alert channel. It contains only aggregates:
- new sign-ups, verifications submitted, approved and waiting;
- matches, messages and payments in the last 24 hours;
- active Plus members;
- open reports and support tickets;
- the funnel counts for the day.

Staff can run the report again from the admin console. Nothing in it identifies a person.

## Analytics funnel (M9)

`funnel_daily (day, event, count)` counts each first step once per person:
- `waitlist_joined`
- `signed_up`
- `verification_submitted`
- `verified`
- `first_match`
- `first_message`
- `first_payment`

It stores only the day and a counter, with no member id, phone, device or IP, so account deletion leaves
nothing to remove. No third-party analytics SDK is in the app. The admin console shows the funnel for the
last 30 days (`GET /admin/v1/ops/funnel?days=`).
