# Architecture (as of M9)

## Runtime view

```
                 Internet (TLS at Railway's edge; locally none)
                 │                         │
      api.<domain> → api:8080     admin: owner decision on Railway (docs/railway.md section 6)
                 │                         │
   ┌─────────────┴──────────┐   ┌──────────┴─────────────┐
   │ api container          │   │ admin container        │
   │  :8080 public /v1,     │◀──│  Blazor Server         │
   │        /health, OpenAPI│   │  calls api:8081 with   │
   │  :8081 /admin/v1 only  │   │  X-Internal-Key        │
   │  (private network)     │   │  (api.railway.internal)│
   └──────┬───────────┬─────┘   └──────────┬─────────────┘
          │           │                    │
     postgres:5432  valkey:6379 ◀──────────┘ (admin uses Postgres for staff identity + audit)
     (no host port) (no host port)
```

Staging and production run this on Railway, region Singapore, since 2026-12-09 (`docs/railway.md`). Each environment
has its own private network. Migrations run as the API's pre-deploy command, and the API runs as one replica.

- **Admin endpoints are internal only.** The API serves `/admin/v1/*` only when the connection arrived on
  port 8081 (checked on the socket, not the Host header) and the `X-Internal-Key` matches. The proxy routes
  only port 8080. A public request to `/admin/...` gets 404, even with the key. Admin endpoints are excluded
  from the public OpenAPI document.
- **Migrations** run in a one-shot `migrate` container (`dotnet SecondChapter.Api.dll migrate`) before the
  API and admin start. They never run from a web process.

## Code layout (apps/api)

| Project | Holds | Depends on |
| --- | --- | --- |
| `SecondChapter.Domain` | Entities and rules (M0: `AuditLogEntry`, `AuditActions`) | nothing |
| `SecondChapter.Application` | Use-case interfaces (`IAuditWriter`), staff roles | Domain |
| `SecondChapter.Infrastructure` | EF Core `AppDbContext`, migrations, Redis/Valkey, staff Identity entities | Application |
| `SecondChapter.ServiceDefaults` | Serilog, Sentry + PII scrubbing, forwarded headers, `/health/*` | ASP.NET Core |
| `SecondChapter.Api` | Endpoints (minimal APIs), internal-port filter, `migrate` command | all above |

The admin app (`apps/admin`) references Infrastructure and ServiceDefaults directly for staff sign-in and audit.
Business data will reach it only through the API's admin endpoints.

## Data (migration `InitialFoundations`)

| Table | Schema | Notes |
| --- | --- | --- |
| `audit_log_ip` | public | Staff-only client IP per audit record; masked after the retention period |
| `audit_log` | public | Append-only. A trigger rejects UPDATE, DELETE and TRUNCATE. Actor, action code, target, short detail, UTC time. Never phone numbers, document content or chat text. |
| `users`, `roles`, `user_roles`, `user_claims`, `user_logins`, `user_tokens`, `role_claims` | staff | ASP.NET Core Identity for staff only. Members never have passwords. |

Naming is snake_case (EFCore.NamingConventions). The migration history table is `__ef_migrations_history`.

## Staff sign-in (admin)

1. Email and password. Lockout for 15 minutes after 5 failures. No self-registration.
2. If no authenticator is enrolled yet, the session can reach only enrolment (QR code or manual key) and
   sign-out. After a verified code, the session is re-issued with `amr=mfa`.
3. Otherwise an authenticator code is needed on every sign-in.
4. Every page except the account pages requires `amr=mfa`, which is set as the default and fallback
   authorization policy. Sessions last 20 minutes (sliding). The security stamp is re-checked every
   5 minutes. Cookies are HttpOnly, SameSite=Strict, and Secure outside Development.
5. Every outcome is written to `audit_log`: success, failure, lockout, wrong code, enrolment, sign-out and
   the seed itself. Failed attempts for unknown emails are recorded as `anonymous`, without the typed email.
6. **Staff IP addresses.** These are stored in `audit_log_ip`, which is kept separate so the append-only
   `audit_log` is never touched. Only staff actions and staff-console sign-in attempts store an IP;
   member activity never does. A daily Hangfire job masks addresses older than `StaffAudit:IpRetentionDays`
   (365 by default, pending counsel): an IPv4 address keeps its first three parts, and an IPv6 address
   keeps its first 48 bits. IPs are never sent to analytics, and the scrubber removes them from Sentry
   events.

The first admin is created at startup from `Admin__Seed__Email` and `Admin__Seed__Password`, only when no
staff account exists.

## Sign-in (M2) and verification (M3)

- **Members** sign in by phone OTP:
  - codes are stored as an HMAC in Valkey, with expiry, an attempt lock and rate limits;
  - JWT access tokens and rotating refresh tokens, stored hashed in `refresh_tokens`;
  - identity fields are set only by the member, and edits are audited by field name;
  - `IIdentityChangeListener` sends verified members back to review.
- **Verification:**
  - `verification_cases` (state machine, one per member) and `verification_documents` (metadata only);
  - files are encrypted in the app (`DocumentCipher`, AES-256-GCM envelope) and stored in S3-compatible
    storage under random keys;
  - `VerificationDocumentJob` deletes files and checks each deletion; `IMemberDataEraser` erases them on
    account deletion.
- **Background jobs** (Hangfire, in the API): staff-IP masking (daily), member-deletion sweep (hourly) and
    verification-document sweep (hourly). Deletions are also queued straight away when they're due.

## Profile, matching, chat and safety (M4–M6)

- **Profile:**
  - `chapter_cards` holds the fields, the rung chosen for each field, and the moderation state of the one
    line;
  - `photos` stores a clear and a blurred object, encrypted, with EXIF stripped;
  - `ProfileProjection` is the single place that decides what another member sees at a given rung.
- **Matching:**
  - `requests` is the source of truth for likes and number requests;
  - `matches` and `reveal_grants` model the pair and the four rungs;
  - also `search_filters`, `daily_matches`, `passes` and `blocks`;
  - `DiscoveryService` holds the visibility rules (active, verified, last 14 days, same state, mutual filters).
- **Chat:**
  - `messages` with bodies encrypted (`Messages:Keys`) and a client idempotency key;
  - SignalR `/v1/hubs/chat` (JWT in the query string) with a group per member, over the Valkey backplane.
- **Notifications:** `notifications` rows name their target. `NotificationService` drops events from actors
  who aren't live.
- **Safety:** `reports` (24-hour due time, outcomes) and `ContentRules` (the checks for profile text and
  early chat).
- **Support:** `support_tickets`, numbered from the `ticket_numbers` sequence, with an escalation job.

## Payments (M7)

- `payments` has one row per checkout. Unique keys are (member, idempotency key), the gateway order id and
  the gateway payment id. `subscriptions` holds paid periods. `processed_webhooks` stores event ids that
  were already handled.
- `IPaymentGateway` has two implementations: `RazorpayGateway` (HttpClient, Basic auth) and a `fake`
  gateway for Development and tests, which is refused in Production. Checkout and webhook signatures are
  checked with HMAC-SHA256 in `RazorpaySignatures`.
- `Payment.MarkPaid` returns false once a payment is paid, so the app's confirmation, a webhook and any
  replay can arrive in any order and the plan starts once.
- `FeatureFlags` (`Features:*`) decide what is sold. The plan screen lists only unlocks whose flag is on,
  and `DiscoveryService.DailyLimitAsync` gives Plus 25 suggestions.
- **Terms.** `Billing:TermsVersion` is sent on the plan screen, must come back at checkout (otherwise
  `terms_changed`), and is stored as `payments.terms_version`. The app builds the clause text from the plan
  screen's values.
- **Renewal and deletion.**
  - `renewal-reminder` runs hourly. It writes one `plan_renewing` notification per renewal
    (`subscriptions.renewal_reminded_for`).
  - `pilot-ending` runs daily at 10:00 IST. Within 7 days of `Features:FreePlusUntil`, while the pilot is on, it
    writes one `pilot_ending` notification to each live member. The notification is its own once-only marker.
  - `BillingMemberEraser` is the first step of account deletion. It cancels any active gateway subscription.
- **Pilot flag.** `Features:FreePlusForAll` gives every member the Plus suggestion limit and closes checkout.
  `Features:FreePlusUntil` (optional) is the planned end, sent as `pilotEndsAt` while the pilot is on and the date
  is ahead. It is information only and does not end the pilot. While free Plus is on, the plan screen leaves
  `reply_guarantee` out of the unlocks unless the member has a plan they paid for; `replyGuaranteeOnPaidPlans` says
  whether paid plans include it.
- The webhook `POST /v1/billing/webhook` is public, anonymous and signature-checked. It is left out of the
  OpenAPI document.

## Hardening (M8)

- **Rate limiting** (`UseRateLimiter`, after authentication):
  - a global sliding window per member id, or per IP for anonymous calls;
  - named per-action policies in `MemberRateLimits`;
  - kept in memory, which is right for a single API instance. Move it to Valkey if the API scales out.
- **Connection pools** are bounded by `DependencyInjection.PostgresConnectionString`: the API 40, Hangfire 10,
  the admin 10. The total stays under Postgres's 100.
- **Recurring jobs:** `data-retention` runs daily at 03:15 UTC (`RetentionOptions`).
- **Filter count preview** (`POST /v1/discovery/filters/preview`, UI checkpoint 1 decision 3): returns
  `{ count }` for filters still being edited, through the same `CandidatesAsync` as the plan screen's live count.
  The filter is built in memory and never added to the context, so nothing is saved and today's list is kept.
  It needs the badge and has its own per-member limit (`member-filter-preview`, 60 per 10 minutes), because
  narrow filters could be used to probe who exists.
- **Chats list previews** (`GET /v1/matches`, UI checkpoint 1 decision 3): each item carries `lastMessage`
  (`text`, cut to 120 characters, `sentAt`, `mine`) and `unread` (messages from the other member not yet seen).
  Two grouped queries per page, not one per match. The list only holds the caller's own matches, so only the two
  members see either field. **Order:** most recent activity first: the newest message's time, or the match's
  creation time when there is no message yet, then id as a tie-break so pages don't overlap. A correlated `MAX`
  over the `(MatchId, SentAt)` index; no migration. Owner decision on E-Q1, 2026-12-06.
- **Pause:** `MemberStatus.Paused` is hidden by `DiscoveryService.Visible()`. Today and likes refuse paused
  members.
- **Backups:** the `backup` service image is in `infra/backup`; see `docs/ops/backup-restore.md`.
- **Load tooling:** the `seed-load` command (Development only) and `apps/api/tools/SecondChapter.LoadTest`.

## Pilot operations (M9)

- **Funnel:** `funnel_daily (day, event, count)`, written through `IFunnel` (`PostgresFunnel`, an upsert
  that never fails the request) from the waitlist, auth, verification, matching, chat and billing code.
  Each event fires only on the member's first occurrence, which is checked against existing rows.
- **Counters:** `IOpsCounters` (`RedisOpsCounters`, 5-minute buckets, 3-hour TTL) for OTP sends and
  failures, payments and webhook rejections.
- **Alerts:**
  - `AlertsJob` runs every 5 minutes and checks the counters, Hangfire monitoring, disk usage and the
    database.
  - `AlertService` de-duplicates through a Valkey `SET NX` with a TTL.
  - Alerts go to `IAlertSink`: `WebhookAlertSink` in deployed environments, `RecordingAlertSink` in
    Development and tests.
- **Health report:** `HealthReportJob` runs daily at 02:30 UTC. It stores `health_reports (day, json)` and
  posts a summary.
- **Feedback:**
  - `feedback` holds a rating, text, context and a member id, the id only when the member opted in;
  - `feedback_prompt_state` records when each member was last asked;
  - both cascade on member deletion.
- **Release:** `.github/workflows/release.yml`. Production runs the `production` image tag, which only that
  workflow moves.

## Ports and environments

| | local (compose) | staging | production (M1) |
| --- | --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | Development | Staging | Production |
| API public / internal | 127.0.0.1:8080 / not published | Railway domain → 8080 / private network only | same as staging |
| Admin | 127.0.0.1:8090 | owner decision (`docs/railway.md` section 6); no public domain until then | login + authenticator, plus the chosen access layer |
| Postgres / Valkey | 127.0.0.1:5440 / 6380 | private network only | private network only |
| Secrets | `infra/.env` (local values) | Railway service variables | Railway service variables, all different |

## Decisions taken in M0

- **Valkey 8 instead of Redis.** Redis 7.4 and later is under RSAL/SSPL or AGPL; Valkey is BSD. The
  protocol is the same, so StackExchange.Redis works unchanged. CLAUDE.md allows either.
- **No FluentAssertions.** Version 8 needs a paid licence. Tests use plain xUnit asserts.
- **QRCoder (MIT)** renders the authenticator QR code on the server. No JavaScript and no third-party call.
- **The site's scripts are external, same-origin files**, so the CSP needs no `unsafe-inline`.
- **Flutter `material_ui` package.** Flutter 3.47 split Material out of the SDK, so the app imports
  `package:material_ui` and analysis runs with `--fatal-infos`.
