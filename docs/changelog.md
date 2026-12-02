# Changelog

## M1 — Promo site and concierge tools (2026-12-02)

- The promo site has every section, in Telugu and English: hero, problem, how verification works,
  the trust charter, the privacy promise, FAQ, the app badge and the footer, plus a draft privacy page.
- Waitlist form with Cloudflare Turnstile (lazy-loaded), and a WhatsApp share card and link.
  Analytics are cookieless (Cloudflare Web Analytics, only when configured).
- `POST /v1/waitlist`:
  - captcha, a per-IP rate limit and CORS;
  - +91 numbers only;
  - duplicates are ignored without revealing them;
  - the exact consent text is stored.
- Admin: a waitlist list and CSV export for support and admin roles. Every call is audited with the
  staff IP.
- Staff IPs live in `audit_log_ip`, a separate table that can be masked. A daily Hangfire job masks them
  after the retention period.
- The staging admin console is reachable only over Tailscale.

## M0 — Foundations (2026-12-01)

- Monorepo layout: `apps/{api,admin,web,mobile}`, `packages/contracts`, `infra`, `docs`.
- API (.NET 10 LTS):
  - Clean Architecture projects;
  - `/health/live`, `/health/ready` (Postgres, Valkey) and `GET /v1/status`;
  - OpenAPI at `/openapi/v1.json`, kept in sync with `packages/contracts/openapi/v1.json` by a test;
  - admin endpoints only on internal port 8081, with a shared key.
- Database: EF Core with Npgsql; first migration `InitialFoundations` creates the staff Identity schema and
  the append-only `audit_log`, which a trigger enforces.
- Observability: Serilog JSON logs; Sentry with PII off and in-app scrubbing of phone numbers, tokens,
  emails and request bodies.
- Admin console (Blazor Server, its own container):
  - staff sign-in with email and password plus a mandatory authenticator app;
  - no self-registration, and the first admin is seeded from secrets;
  - lockout after 5 failures, 20-minute sessions;
  - every sign-in outcome audited.
- Promo site (Astro + Tailwind): one static page with a Telugu/English toggle, a strict CSP and Cloudflare
  Pages headers.
- Mobile (Flutter, Android 8+):
  - English and Telugu localisation, ready for Hindi;
  - large-text, high-contrast theme;
  - a hello screen that calls `/v1/status`;
  - widget tests, including 200% text and accessibility guidelines.
- Infra:
  - local docker-compose (Postgres 17, Valkey 8, migrate, api, admin);
  - Coolify staging stack;
  - `.env` examples for local, staging and production;
  - smoke test.
- CI (GitHub Actions): tests for every app; on `main`, push images to GHCR, then the Coolify webhook, then
  a smoke test of the deployed version.
