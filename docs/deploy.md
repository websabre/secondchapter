# Deploy runbook

Pipeline: push to `main`, then GitHub Actions (`.github/workflows/ci.yml`) runs these steps:

1. Tests: API, admin, web, mobile, and compose-file validation.
2. Build `second-chapter-api` and `second-chapter-admin` and push them to GHCR, tagged `sha-<commit>` and
   `staging`.
3. Call the Coolify deploy webhook for the staging resource.
4. Run `infra/scripts/smoke.sh`, which waits until `/v1/status` reports `sha-<commit>`.

## One-time setup: staging (owner actions)

These are tracked in `docs/open-questions.md`. The values marked TODO are not known yet.

1. **Server.** Choose the provider: DigitalOcean Bangalore or AWS Hyderabad. Create a small VPS in the India
   region and use SSH keys only.
   - Firewall: allow 22 (your IPs only), 80 and 443. Nothing else.
   - Turn on automatic security updates.
2. **Coolify.** Install Coolify on the server. In Coolify:
   - Add the server.
   - Create a project "second-chapter" with an environment "staging".
   - Add a **Docker Compose** resource from this repo, using compose file
     `infra/coolify/docker-compose.staging.yml`.
   - Add GHCR registry credentials: a GitHub token with `read:packages`.
3. **Environment variables.** In the Coolify resource, set every variable from
   `infra/env/staging.env.example`. Generate each secret with `openssl rand -base64 32`, and use values that
   appear nowhere else.
4. **API domain.** In the Coolify UI, give **only** the `api` service a domain:
   `https://<api-staging-domain>:8080`. Do **not** add a domain or port mapping for 8081, `postgres`,
   `valkey`, `migrate` or `admin`.
   - Optional: if Coolify's health status shows the `migrate` service as stopped, add
     `exclude_from_hc: true` to that service in Coolify's compose editor. It's a Coolify-only key, so it
     isn't in the committed file, which plain Docker Compose has to validate.
5. **Admin over Tailscale.** Decided 2026-12-02: the staging admin is never on the public internet.
   - Install Tailscale on the server and join it to your tailnet: `tailscale up --ssh=false`.
   - The compose file publishes the admin only on the server's loopback, `127.0.0.1:8090`. Expose it to
     the tailnet with HTTPS: `sudo tailscale serve --bg --https=443 http://127.0.0.1:8090`.
   - Staff open `https://<server>.<tailnet>.ts.net`. Tailscale issues the certificate, so the admin's
     Secure cookies work.
   - Add testers to the tailnet. Remove them when they leave.
   - Check the current Tailscale free-plan terms for your number of users (open question).
   - Production (M3, before reviewers start): sign-in plus the authenticator code, plus Tailscale or an IP
     allowlist once reviewers are named and their locations fixed.
6. **Deploy webhook.** In Coolify, under the resource's Webhooks, copy the deploy URL. Create an API token
   with deploy permission.
7. **GitHub.** Push this repo. In Settings, then Environments, create **staging** and add:
   - secrets: `COOLIFY_DEPLOY_WEBHOOK` (the URL from step 6) and `COOLIFY_API_TOKEN`;
   - variables: `STAGING_API_URL` (for example `https://api-staging.<domain>`) and `STAGING_ADMIN_URL`.
     Leave `STAGING_ADMIN_URL` empty, because the admin is reachable only over Tailscale and the CI runner
     is not on the tailnet.

   Under Actions, then General, set Workflow permissions to "Read and write". The default `GITHUB_TOKEN`
   then pushes to GHCR, and the workflow's `packages: write` permission covers that job.
8. **First deploy.** Push to `main`. Then:
   - Watch the `deploy-staging` job. Its log is the M0 checkpoint evidence.
   - From a tailnet device, sign in to the admin as the seed admin and enrol an authenticator.
   - Sign out, then confirm that sign-in asks for a code.

## Promo site (Cloudflare Pages)

Build-time variables in Cloudflare Pages (none are secret):

| Variable | Value |
| --- | --- |
| `PUBLIC_API_URL` | `https://<api-domain>` (used for the form and in the CSP `connect-src`) |
| `PUBLIC_SITE_URL` | `https://<site-domain>` (share card URLs) |
| `PUBLIC_TURNSTILE_SITE_KEY` | Turnstile site key |
| `PUBLIC_CF_ANALYTICS_TOKEN` | Web Analytics token (optional) |
| `PUBLIC_CONTACT_EMAIL` | Contact address (optional until decided) |

The API needs `TURNSTILE_SECRET_KEY` and `SITE_ORIGIN` (Coolify secrets; see `infra/env/*.env.example`).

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

- Create a **private** bucket in India (for example DigitalOcean Spaces BLR1, or AWS S3 ap-south-2
  Hyderabad). Create an access key scoped to this bucket only. Never enable public access or a CDN on it.
- Set `DOCUMENTS_*` in Coolify (see `infra/env/*.env.example`). The master key is
  `openssl rand -base64 32`, it is different per environment, and only the API container gets it.
- Backstop lifecycle rule: expire objects under `verification/` after 45 days (longer than the appeal
  window). The app deletes documents after review and checks each deletion; this rule only catches
  something the app missed.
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
4. Set `RAZORPAY_KEY_ID` and `RAZORPAY_KEY_SECRET` as Coolify secrets. Turn on `FEATURE_PAID_PLANS=true`
   only after the price is final and a test payment has passed on staging (M7 demo, step 8).

## Rollback

Every image is also tagged `sha-<commit>`. In Coolify, set `IMAGE_TAG=sha-<good commit>` and redeploy.
Migrations only ever go forward. A release that needs a schema rollback ships a new forward migration.

## Production (M1, release flow M9)

Use the same compose file and a separate Coolify environment on a separate server. Production differs from
staging in these ways:

- `ASPNETCORE_ENVIRONMENT=Production`;
- `IMAGE_TAG=production`, a tag that only the release workflow moves;
- all secrets are different from staging's;
- backups are on from day one: a nightly encrypted dump to a second India-region bucket, plus a monthly
  restore drill (`docs/ops/backup-restore.md`). WAL archiving is an open question.

**Releasing.**
1. Check the change on staging. The staging smoke test prints the version (`sha-xxxxxxx`).
2. Run the `release` workflow with target `production` and that version. The `production` GitHub
   environment should have required reviewers, so a second person approves.
3. The workflow moves the `production` tag of the api, admin and backup images to that sha, then triggers
   the Coolify production webhook. It then runs `infra/scripts/smoke.sh` until `/v1/status` reports exactly
   that version.
4. Run `infra/scripts/release-check.sh` before any release that touches sign-in, chat, photos, payments or
   backups (CLAUDE.md release checklist).

**Rollback:** run the workflow again with the previous good sha. Migrations only go forward.

**Alerts (M9).**
- Set `ALERT_WEBHOOK_URL` (an incoming webhook of the team's chat channel) and `ALERT_ENVIRONMENT=production`.
- After the first deploy, use "Send test alert" on the admin Operations page. The same check is in the
  release checklist below.
- Production refuses nothing if the URL is empty; alerts then go only to the logs and Sentry, and the test
  button fails with `alert_failed`.

**Uptime (M9).** The API cannot report that it is down itself. Run Uptime Kuma on a separate small machine,
or use any external uptime service. TODO(owner): choose one; Uptime Kuma is MIT-licensed and free.
- Check `https://<api-domain>/health/ready` every minute, and alert the same channel after 2 failures.
- Check the promo site every 5 minutes.
- Do not monitor the admin: it is reachable only over Tailscale.

## Maintenance and forcing an update (slice K)

The app reads `GET /v1/status` when it starts and when it comes back to the foreground. Three settings drive it, set
in Coolify and applied by a restart of the API:

- `APP_MAINTENANCE=true` shows every member the maintenance screen, with `APP_MAINTENANCE_UNTIL` as the expected end
  if set (ISO 8601, UTC). The API keeps running and `status` stays `ok`, so uptime checks don't alert. Set it back to
  `false` and restart when done; the app's Try again button, or reopening the app, lets members back in.
- `APP_MIN_VERSION=1.2.0` asks anyone on an older app to update before going on; the screen opens the Play Store
  listing. Raise it only after the new version is live on the Play Store for everyone, or members are locked out
  with nothing to update to. Empty means any version may run. A value that isn't `major.minor.patch` stops the API
  from starting, so a typo is caught at deploy.

When the API itself is down (a deploy or an outage), the app can't read the flag; it shows "We can't reach Second
Chapter" with Try again instead.

## Rotating secrets

- `INTERNAL_API_KEY`: change it in Coolify, then redeploy both api and admin together.
- `ADMIN_SEED_PASSWORD`: used only while the staff table is empty. After the first admin has signed in,
  clear it.
- TODO(M3): a password-change and authenticator-reset flow for staff.
