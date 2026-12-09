# Deploy runbook

Staging and production run on **Railway**, region Southeast Asia (Singapore), owner decision 2026-12-09.
`docs/railway.md` has the services, their settings, the one-time setup, and every Railway assumption still to
verify. This page covers the pipeline and the day-to-day procedures.

Pipeline: push to `main`, then GitHub Actions (`.github/workflows/ci.yml`) runs these steps:

1. Tests: API, admin, web, mobile, and compose-file validation (the local stack).
2. Build `second-chapter-api`, `second-chapter-admin` and `second-chapter-backup` and push them to GHCR, tagged
   `sha-<commit>` and `staging`.
3. `infra/scripts/railway-deploy.sh api` with the staging project token. It starts a fresh deployment, so Railway
   pulls the `staging` tag again, runs the migrations as the pre-deploy command, then starts the new version.
4. Run `infra/scripts/smoke.sh`, which waits until `/v1/status` reports `sha-<commit>`.
5. `infra/scripts/railway-deploy.sh admin backup` (a service never deployed yet, such as `backup` today, is skipped).

## Looking at the API

- `https://<api-domain>/openapi/v1.json` is the OpenAPI document, published in every environment. The same file is
  in `packages/contracts/openapi/v1.json`.
- `https://<api-domain>/docs` is Swagger UI over that document, and `/` redirects there. It's on outside Production.
  In Production it's off, and `/` is 404; `OpenApi__Ui=true` turns it on.
  - Endpoints that need a member call "Authorize" with a member access token. Staging issues those through the
    normal sign-in, with codes shown in the admin's Test codes page.
- The admin endpoints (`/admin/v1/...`) aren't in the public document or reachable on the public domain.

## One-time setup

Follow `docs/railway.md`, section 7, for staging first and then production. It covers the project, the
environments, the services, the bucket, the variables, the domains, the tokens and the GitHub environments. The
open decisions it needs (the Railway plan, admin access, the offsite backup provider) are tracked in
`docs/open-questions.md`.

## Promo site (Cloudflare Pages)

Build-time variables in Cloudflare Pages (none are secret):

| Variable | Value |
| --- | --- |
| `PUBLIC_API_URL` | `https://<api-domain>` (used for the form and in the CSP `connect-src`) |
| `PUBLIC_SITE_URL` | `https://<site-domain>` (share card URLs) |
| `PUBLIC_TURNSTILE_SITE_KEY` | Turnstile site key |
| `PUBLIC_CF_ANALYTICS_TOKEN` | Web Analytics token (optional) |
| `PUBLIC_CONTACT_EMAIL` | Contact address (optional until decided) |

The API needs `Turnstile__SecretKey` and `Cors__SiteOrigins__0` (Railway variables on the api service; see
`infra/railway/api.env.example`).

Either connect the repo in Cloudflare Pages (build command `npm ci && npm run build`, root `apps/web`,
output `dist`), or set `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` (secrets) and `CLOUDFLARE_PAGES_PROJECT`
(variable), and the `deploy-web` job uploads a `staging` preview on each push to `main`.

## Mobile builds

CI builds a debug APK against `STAGING_API_URL` on every push.

**Store builds (M9).** Run the `release` workflow (Actions, then release, then Run workflow) with target
`android` and a build number higher than the last one uploaded.
- The workflow signs with the upload key from the `android-release` environment secrets and builds with
  R8, obfuscation and `-PrequireReleaseSigning=true`, so a missing key fails the build.
- It keeps the `.aab`, the R8 mapping and the Dart symbols for 30 days. Keep the mapping and symbols
  privately to read crash stack traces; never ship them.
- Upload the bundle to Play Console internal testing first.
- Store texts and the Data safety draft are in `docs/store/`.
- Locally, `android/key.properties` (copy `key.properties.example`) does the same. Without a key,
  `flutter build` falls back to the debug key with a warning; Play refuses those bundles.

## Verification documents (M3)

- The bucket is the private Railway bucket `documents` of each environment (`docs/railway.md`). Never make it
  public.
- Set `Documents__*` on the api service only (see `infra/railway/api.env.example`). The master key is
  `openssl rand -base64 32`, it is different per environment, and only the API gets it.
- Backstop lifecycle rule: expire objects under `verification/` after 45 days (longer than the appeal
  window). The app deletes documents after review and checks each deletion; this rule only catches
  something the app missed. Railway buckets support it; the command is in `docs/railway.md`, section 7, step 4.
- Key rotation: add `Documents__MasterKeys__k2`, set `Documents__CurrentKeyId=k2`, and keep `k1` until every
  document encrypted with it has been deleted.
- Staging runs `VERIFICATION_IDENTITY_PROVIDER=fake` (test mode). Production refuses `fake`, so verification
  says "not available" until a provider is integrated.

## Payments: Razorpay (M7)

1. Create the Razorpay account and complete KYC. Use test-mode keys for staging and live-mode keys for
   production, and never share keys between them.
2. Create the monthly plan in the dashboard (Subscriptions → Plans) at the agreed price. Put its id in
   `RAZORPAY_MONTHLY_PLAN_ID`, and the same price in `PLUS_MONTH_PRICE_PAISE`.
3. Add a webhook at `https://<api-domain>/v1/billing/webhook` with a new secret (`RAZORPAY_WEBHOOK_SECRET`).
   Choose these events: `payment.captured`, `payment.failed`, `order.paid`, `subscription.charged`,
   `subscription.cancelled` and `subscription.halted`.
4. Set `Billing__KeyId` and `Billing__KeySecret` on the api service. Turn on `Features__PaidPlans=true`
   only after the price is final and a test payment has passed on staging (M7 demo, step 8).

## Production (M1, release flow M9)

Production is the `production` environment of the same Railway project, set up the same way as staging
(`docs/railway.md`). It differs from staging in these ways:

- `ASPNETCORE_ENVIRONMENT=Production`;
- its images use the tag `production`, which only the release workflow moves;
- every secret is different from staging's, including the Railway project token;
- backups are on from day one: a nightly encrypted dump to an offsite bucket at another provider, plus a monthly
  restore drill (`docs/ops/backup-restore.md`). WAL archiving is an open question.

**Releasing.**
1. Check the change on staging. The staging smoke test prints the version (`sha-xxxxxxx`).
2. Run the `release` workflow with target `production` and that version. The `production` GitHub environment has
   required reviewers, so a second person approves before anything runs.
3. The workflow then does these steps:
   - It checks that the `ci` workflow passed on `main` for that commit. It does not rebuild: production runs the
     image bytes that staging ran.
   - It moves the `production` tag of the api, admin and backup images to that sha.
   - It runs `infra/scripts/railway-deploy.sh api` with the production project token. Railway runs the migrations as the
     pre-deploy command; if they fail, the old version keeps serving.
   - It runs `infra/scripts/smoke.sh` until `/v1/status` reports exactly that version.
   - It deploys `admin` and `backup` with the same script.
4. Run `infra/scripts/release-check.sh` before any release that touches sign-in, chat, photos, payments or
   backups (CLAUDE.md release checklist).

**Rollback:** run the workflow again with the previous good sha. Migrations only go forward. A release that needs
a schema rollback ships a new forward migration.

**Alerts (M9).**
- Set `Alerts__WebhookUrl` (an incoming webhook of the team's chat channel) and `Alerts__Environment=production`.
- After the first deploy, use "Send test alert" on the admin Operations page. The same check is in the
  release checklist below.
- Production refuses nothing if the URL is empty; alerts then go only to the logs and Sentry, and the test
  button fails with `alert_failed`.

**Uptime (M9).** The API cannot report that it is down itself. Use a monitor outside Railway: Uptime Kuma on a
separate small machine, or any external uptime service. TODO(owner): choose one; Uptime Kuma is MIT-licensed and
free.
- Check `https://<api-domain>/health/ready` every minute, and alert the same channel after 2 failures.
- Check the promo site every 5 minutes.
- Monitor the admin only if it gets a public domain (`docs/railway.md`, section 6).

## Maintenance and forcing an update (slice K)

The app reads `GET /v1/status` when it starts and when it comes back to the foreground. Three settings drive it, set
on the api service in Railway and applied by deploying the staged change:

- `AppStatus__Maintenance=true` (`APP_MAINTENANCE` locally) shows every member the maintenance screen, with `AppStatus__MaintenanceUntil` as the expected end
  if set (ISO 8601, UTC). The API keeps running and `status` stays `ok`, so uptime checks don't alert. Set it back to
  `false` and deploy when done; the app's Try again button, or reopening the app, lets members back in.
- `AppStatus__MinAppVersion=1.2.0` (`APP_MIN_VERSION` locally) asks anyone on an older app to update before going on; the screen opens the Play Store
  listing. Raise it only after the new version is live on the Play Store for everyone, or members are locked out
  with nothing to update to. Empty means any version may run. A value that isn't `major.minor.patch` stops the API
  from starting, so a typo is caught at deploy: Railway's health check fails and the running version stays.

When the API itself is down (a deploy or an outage), the app can't read the flag; it shows "We can't reach Second
Chapter" with Try again instead.

## Rotating secrets

- `InternalApi__Key`: change it on the api service. The admin's `AdminApi__InternalKey` references it
  (`${{api.InternalApi__Key}}`). Redeploy api, then admin, straight after each other.
- `Admin__Seed__Password`: used only while the staff table is empty. After the first admin has signed in,
  clear it.
- `RAILWAY_TOKEN` (GitHub environments): create a new project token in Railway, replace the GitHub secret, then
  delete the old token.
- TODO(M3): a password-change and authenticator-reset flow for staff.
