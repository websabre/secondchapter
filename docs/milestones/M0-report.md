# M0 — Foundations: status report

Spec: [M0.md](M0.md). Checkpoint: "push to main deploys to staging; a health check and
a hello screen work end to end."

## Status

| Item | State |
| --- | --- |
| Monorepo layout | Done |
| ASP.NET Core solution, Clean Architecture, health endpoint | Done; tested |
| PostgreSQL + EF Core migrations | Done; applied on a clean DB and re-applied (idempotent) |
| Redis (Valkey) | Done; in readiness check |
| docker-compose for local dev | Done; full stack up, smoke test passes |
| GitHub Actions: build, test, push images | Written and validated locally; **not run yet** (repo not on GitHub) |
| Coolify deployment to staging | Compose stack and webhook step written; **blocked** on server, Coolify, domain (owner actions) |
| Three environments with separate secrets | Done: Development/Staging/Production settings + env examples per environment |
| Structured logging and Sentry | Done; Sentry inactive until DSNs exist |
| Astro site skeleton | Done; tested |
| Flutter skeleton, Telugu/English, large-text theme | Done; widget tests pass; debug APK builds |
| Blazor admin skeleton behind a login | Done: email + password + mandatory TOTP, lockout, audit; tested |

**Checkpoint:** the local end-to-end run passes. The staging deploy log can't be produced until the
owner actions in [open-questions.md](../open-questions.md) are done. After that, the `deploy-staging` job
log is the evidence.

## Test results (2026-12-01, local)

| Suite | Result |
| --- | --- |
| API unit tests (`SecondChapter.UnitTests`) | 32 passed |
| API tests, Testcontainers Postgres + Valkey/Redis (`SecondChapter.Api.Tests`) | 13 passed |
| Admin sign-in tests, Testcontainers (`SecondChapter.Admin.Tests`) | 14 passed |
| Promo site (`astro check`, build, `node:test`) | 0 errors, 5 passed |
| Mobile (`flutter analyze --fatal-infos`, `flutter test`) | 0 issues, 12 passed |
| Local stack smoke test (`infra/scripts/smoke.sh`) | all checks passed |

## Demo script (about 10 minutes, on your Mac)

1. `cp infra/env/local.env.example infra/.env && docker compose -f infra/docker-compose.yml --env-file infra/.env up -d --build`
2. `docker compose -f infra/docker-compose.yml ps -a` shows `migrate` exited (0), and postgres, valkey, api
   and admin running and healthy.
3. Run `infra/scripts/smoke.sh`. Every line should say `ok`.
4. Open http://localhost:8080/v1/status, then http://localhost:8080/openapi/v1.json. Note that there are no
   `/admin` paths.
5. Run `curl -i -H "X-Internal-Key: local-dev-internal-key" http://localhost:8080/admin/v1/ping`. It returns
   **404** on the public port, even with the key.
6. Open http://localhost:8090. You are sent to Sign in. Use `admin@localhost.test` / `Local-Dev-Only-1!`.
   You land on "Set up your authenticator app". Scan the QR code with any authenticator app and enter the
   code. The console then shows "Hello, admin@localhost.test" with roles and "Connected to second-chapter-api".
7. Sign out, then sign in again. A 6-digit code is now required. Try a wrong code once, then the right one.
8. Look at the audit trail:
   `docker compose -f infra/docker-compose.yml exec postgres psql -U secondchapter -c "select actor, action, detail, at from audit_log order by id"`.
   Then try `... -c "delete from audit_log"`. It fails with "audit_log is append-only".
9. Promo site: `cd apps/web && npm ci && npm run dev`, open the page and press **తెలుగు**. Reload: the choice
   is remembered.
10. Mobile: start an Android emulator, then
    `cd apps/mobile && flutter run --dart-define=API_BASE_URL=http://10.0.2.2:8080 --dart-define=APP_ENV=local`.
    You should see "Welcome" and "Connected to the server (development)". Tap **తెలుగు**. Then set the phone's
    font size to the largest: the text grows and nothing is cut off.

Once staging exists, step 3 becomes `API_URL=https://<api-staging> ADMIN_URL=https://<admin-staging> infra/scripts/smoke.sh`.

## What I did not do

- **Live staging deploy and its log.** This needs the server, Coolify, the GitHub repo, a domain and the
  Sentry DSNs (owner actions). The runbook is in [deploy.md](../deploy.md).
- **Running CI on GitHub.** The workflow parses and every step runs locally, but no hosted run has happened.
- **Staff management UI** (create staff, assign roles, reset an authenticator). Only the seed admin exists.
  Planned for M3, alongside the reviewer queue.
- **Authenticator recovery codes.** A staff member who loses their phone has to be reset by an admin. The
  reset tool is in M3. Until then, the seed admin can only be recovered by a database operation.
- **Sentry in the Flutter app** (M2, with real DSNs). The optional Truecaller and passkey work is M2.
- **Waitlist form, Turnstile and the WhatsApp share card** on the promo site (M1).
- **Production server and backups.** M1, by the agreed plan.
- **Grafana, Loki or Uptime Kuma, and alerts.** M1 and M8.
- **IP address in staff audit records.** Not stored yet. It needs a decision, because it is personal data
  with a retention question.

## TODOs left in code

`grep -rn "TODO(" apps infra .github` lists them. The main ones:

- `TODO(owner)`: GHCR owner, Sentry DSNs and the final Android application ID.
- `TODO(M1)`: waitlist form, Turnstile CSP entries, `og:image`.
- `TODO(M2)`: persist the app language, Flutter Sentry.
- `TODO(M3)`: staff password change and authenticator reset.
- `TODO(M8)`: pin GitHub Actions to commit SHAs.
- `TODO(M9)`: Android release signing.
- `TODO(content)`: native-speaker review of the Telugu text.
