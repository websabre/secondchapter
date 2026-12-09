# Going live: what production needs

**For:** the product owner and whoever provisions and runs the servers.
**State on 2026-12-06:** milestones M0 to M9 and the UI redesign (slices A to K) are built and tested. All code is
on GitHub (`websabre/secondchapter`, branch `main`). **Nothing is deployed yet:** no staging server, no production
server, and no Play Store listing.
**Hosting changed on 2026-12-09:** staging and production run on **Railway, region Singapore**, instead of Coolify on
an India-region VPS (owner decision; `docs/railway.md`).

This document lists everything between today and real members using the app: what is still to be built, what to
provision, which accounts and keys to obtain, the decisions only you can make, and the order to do it in. The
procedure detail stays in the runbooks it links to (`docs/deploy.md`, `docs/ops/*`, `docs/security/*`).

Each item is marked:
- **[Build]** engineering work still to do;
- **[Owner]** an account, purchase or decision only you can make;
- **[Counsel]** a lawyer or chartered accountant must confirm;
- **[Config]** a setting to enter at deploy time.

---

## 1. Blockers: production will not work without these

The code refuses to fake these in production. That's deliberate, and it means the app stays closed until each one
is done.

| # | Blocker | What happens today in production | What is needed |
| --- | --- | --- | --- |
| B1 | **Play Integrity (app attestation)** | `ATTESTATION_MODE=play-integrity` is required in production. The check is not implemented and **fails closed**, so the API refuses to send any sign-in code. **No one can sign in.** | **[Owner]** a Google Cloud project linked to the Play Console listing, and a service account. **[Build]** call `decodeIntegrityToken` in `ConfiguredAttestationVerifier` (`OtpSenders.cs`), and have the app request a token per code. About 1 to 2 days once the accounts exist. |
| B2 | **Sending sign-in codes** | The WhatsApp sender is built, but has no credentials. There's no SMS sender. | **[Owner]** Meta business verification, a WhatsApp Business phone number, and an approved AUTHENTICATION template in English and Telugu. Pin the Graph API version. **SMS fallback** needs a DLT-registered sender ID and template with an Indian SMS provider, then **[Build]** an `IOtpSender` for it. You can launch with WhatsApp only, but members without WhatsApp then can't join. |
| B3 | **Identity check for Clear-to-Match** | Production refuses the `fake` identity provider. With none configured, verification says "not available", and because feeds show only verified people, **nobody appears in anyone's feed**. | **[Owner] decision:** (a) choose an ID and selfie-liveness provider (FR-10), then **[Build]** its integration and capture screen; or (b) approve a **reviewer-only** mode for the pilot, where the human review of the decree or death certificate plus a person check is the whole verification. Option (b) is a small **[Build]** (a `manual` provider value) and changes the spec, so it needs your sign-off. |
| B4 | **Play Store listing** | The app ID is a placeholder (`com.secondchapter.app`), and it can never change after the first upload. | **[Owner]** final app name, final `applicationId`, Play developer account, upload key custody, and Play App Signing (see section 7). |
| B5 | **Domain and DNS** | No domain exists. | **[Owner]** the product name and a domain. Subdomains are in section 3. |
| B6 | **"Your data stays in India" in public copy** | Since 2026-12-09 production data is in Singapore (Railway). The promo site's hero fact (`hero.fact.india` in `apps/web/src/i18n/strings.ts`) and the `/privacy` page ("On servers in India", "Your data is kept on servers in India") would be false. | **[Counsel]** words the data-location statement (Singapore, plus the Sentry EU exception) and confirms the DPDP position on the transfer. Then **[Build]** change the copy in English and Telugu. Must be done before any real member's data goes to production. |
| B7 | **Railway plan and registry access** | Railway pulls private GHCR images only on the Pro plan; the account is on Hobby. | **[Owner]** upgrade to Pro, or make the images public (`docs/railway.md`, section 7, step 1). |

**Not blockers for a free pilot**, but needed before charging money: Google Play Billing (section 7) and the
counsel items in section 8.

---

## 2. What runs in production

```text
                         Members (Android, iPhone)               Visitors (promo site)
                                │ HTTPS                                │ HTTPS
                                ▼                                      ▼
                    api.<domain>  (Railway domain, TLS)       <domain> on Cloudflare Pages (static)
                                │                                      │ waitlist form, Turnstile
                                ▼                                      ▼
 ┌────────────── Railway project "second-chapter", environment production, region Singapore ──────────────┐
 │  api :8080 public (/v1, /health, OpenAPI) ── :8081 private network only (/admin/v1), no domain         │
 │   ├─ pre-deploy: EF Core migrations      ├─ SignalR chat hub (Valkey backplane)                        │
 │   └─ Hangfire jobs (in the API process; storage in Postgres)        1 replica (docs/railway.md)        │
 │  admin (Blazor Server) → api.railway.internal:8081; public access: owner decision                     │
 │  postgres (Railway template, volume, no TCP proxy)   valkey 8 (no volume, no domain)                   │
 │  backup (cron, nightly, encrypted, exits)            bucket "documents" (private)                      │
 └──────────────────────────────────────────────────────────────┬────────────────────────────────────────┘
                                                                 │ S3 API (rclone)
                                                                 ▼
                                           Offsite backup bucket at another provider (separate key)

 Outside Railway: Sentry EU (errors) · uptime monitor elsewhere · alert chat webhook ·
 Razorpay (payments) · Apple (in-app purchase) · Meta WhatsApp (codes) · Google Play (distribution, integrity)
```

**Staging** is a second environment in the same Railway project, with its own private network, secrets and
test-mode providers, running the image tag `staging`. **Production** runs the tag `production`, which only the
release workflow moves (`.github/workflows/release.yml`).

---

## 3. Infrastructure to provision

### 3.1 Railway

| Item | Purpose | Recommendation | Status |
| --- | --- | --- | --- |
| Railway project `second-chapter` | Staging and production environments | Region Southeast Asia (Singapore) for every service | **[Owner]** |
| Railway plan | Private GHCR images | Pro (B7) | **[Owner]** |
| Uptime monitor | Detects "API down", which the API can't report itself | Outside Railway: Uptime Kuma on a small machine elsewhere, or a hosted free tier | **[Owner]** choose |

- **Services and settings:** `docs/railway.md`, sections 1 and 2.
- **Sizing:** the load test passed at twice pilot scale (400 users at once, read p95 15 ms), but on a 10-core laptop
  (`docs/ops/load-test.md`). **[Build]** re-run it against staging on Railway, and set the service resource limits
  from that result.
  - Connection pools are capped (API 40, Hangfire 10).
  - The API stays at one replica (`docs/railway.md`, "Why one replica").
- **Hardening:** what a VPS needed (SSH keys, firewall, OS updates) is Railway's job now. What remains ours:
  - no public networking on postgres, valkey, backup, or on the API's port 8081;
  - the Postgres TCP proxy is on only during a restore;
  - project tokens are scoped to one environment;
  - the people with access to the Railway project are kept to a named few. **[Owner]** list them.

### 3.2 Platform software

| Software | Why | Licence |
| --- | --- | --- |
| Railway (hosted) | Runs the services, TLS on the public domains, private networking, variables, cron, buckets | Paid service (B7) |
| Railway CLI (`@railway/cli`) | Setup and restore by hand (`infra/scripts/railway-restore.sh`); CI deploys use the GraphQL API through `infra/scripts/railway-deploy.sh` (curl and jq) | MIT ([Verify] the package licence) |
| Tailscale (only if admin option B) | Staff reach the admin console | Free plan; **[Owner]** check the user limit |

### 3.3 Storage

| Bucket | Contents | Rules |
| --- | --- | --- |
| Documents (production) | Railway bucket `documents`: verification documents under `verification/`, profile photos (clear and blurred) under `photos/`. Both are encrypted by the app with a per-environment master key. | Private, keys only on the api service. Lifecycle backstop: expire **only `verification/`** after 45 days (Railway buckets support it; applied on staging 2026-12-09). **A bucket-wide rule would delete members' photos.** |
| Documents (staging) | The same, with test data | The staging environment's own bucket |
| Backups (production) | Nightly `pg_dump`, encrypted with `age` before upload | At **another provider** than Railway, separate key. Keep 14 days (**[Counsel]**, see section 8). **[Owner]** choose the provider; an India-region bucket keeps the backup copy in India. |

### 3.4 Domains, DNS and TLS

| Name | Points to | TLS |
| --- | --- | --- |
| `<domain>` (promo site) | Cloudflare Pages | Cloudflare |
| `api.<domain>` | Railway, production `api` service (port 8080) | Railway |
| `api-staging.<domain>` | Railway, staging `api` service | Railway |
| Admin | **Owner decision** (`docs/railway.md` section 6): `admin.<domain>` behind sign-in, optionally Cloudflare Access; or no public domain and Tailscale | Railway, or Tailscale |

### 3.5 Code, images and pipeline

- **GitHub:** repository `websabre/secondchapter` (pushed 2026-12-06). **[Config]**
  - Settings → Actions → General: set Workflow permissions to "Read and write" (the CI job pushes images to GHCR).
  - Create the environments `staging`, `production` (with required reviewers, so a second person approves each
    release), `android-release` and `ios-release`.
  - Add the secrets and variables in section 5.
- **Registry:** GHCR. The images are `second-chapter-api`, `second-chapter-admin` and `second-chapter-backup`, each
  tagged `sha-<commit>`, plus `staging` or `production`. Railway needs a GitHub token with only `read:packages`,
  as each image service's registry credentials.
- **Pipeline:**
  - `ci.yml` runs on every push. It tests the API, admin, web and mobile, validates the compose files, builds the
    images, redeploys the Railway staging services, and smoke-tests until `/v1/status` reports the new sha.
  - `release.yml` is run by hand and approved by a second person. It checks CI passed for the sha, moves the
    `production` tag to it, deploys the Railway production services with `infra/scripts/railway-deploy.sh`, and smoke-tests. It also
    builds the signed Android bundle and the iPhone build for TestFlight.

---

## 4. Tech stack in production

| Layer | Technology | Version (pinned in repo) | Notes |
| --- | --- | --- | --- |
| Mobile | Flutter (Dart), Android only | Dart SDK ^3.14 | English and Telugu; R8 and obfuscation; secure flag on photo screens |
| Mobile libraries | `http`, `signalr_netcore`, `flutter_secure_storage`, `local_auth`, `razorpay_flutter`, `image_picker`, `file_picker`, `share_plus`, `url_launcher` | see `pubspec.yaml` | All permissive licences |
| Promo site | Astro and Tailwind, static output | Astro 7.4, Tailwind 4.3 | Cloudflare Pages; Turnstile on the waitlist |
| API | ASP.NET Core minimal APIs, modular monolith | .NET 10 (SDK 10.0.400, LTS) | REST under `/v1`; OpenAPI in `packages/contracts/openapi/v1.json` |
| Admin | Blazor Server | .NET 10 | Identity with password and mandatory authenticator code; roles reviewer, support, admin |
| Data | PostgreSQL with EF Core and Npgsql | Postgres 17 ([Verify] the Railway template's version), Npgsql EF 10.0 | snake_case; migrations run as the api service's pre-deploy command |
| Cache and real time | Valkey (Redis-compatible), SignalR backplane | Valkey 8 | BSD; OTP hashes, rate limits, counters |
| Background jobs | Hangfire on PostgreSQL storage | 1.8 | 11 recurring jobs, for example deletion sweep, retention, renewal and pilot reminders, alerts, health report |
| Object storage | S3-compatible (AWS SDK) | AWSSDK.S3 4.1 | Documents and photos, encrypted before upload |
| Payments | Razorpay (UPI, cards, subscriptions, webhooks) | `razorpay_flutter` 1.4 | Off in production until paid plans start |
| Logs | Serilog, compact JSON to stdout | Serilog 11 | Read in Railway's logs. Grafana and Loki aren't set up; optional later. |
| Errors | Sentry (hosted, EU), PII off, scrubbed | Sentry .NET 7.1 | API and admin. **The app has no Sentry** (open question). |
| Alerts | `AlertsJob` → chat webhook (Slack, Google Chat or Discord) | built in | OTP and payment failures, job backlog, disk over 80%, verification over 48 hours, overdue reports |
| Uptime | Uptime Kuma or a hosted check | MIT | Outside Railway |
| Backups | `pg_dump`, `age` encryption, `rclone` upload | built in `infra/backup` | Nightly at 02:00 IST; monthly restore drill |

**Not in production now** (built behind interfaces, or out of scope):
- push notifications (FCM);
- OCR of documents;
- LLM moderation;
- Truecaller;
- iOS on the App Store (TestFlight pilot first: docs/ios.md);
- calls.

The app works without them: notifications are in-app and real time, and every photo and document is checked by a
person.

---

## 5. Accounts, keys and configuration

### 5.1 Third-party accounts

| Service | Used for | Staging | Production | Who |
| --- | --- | --- | --- | --- |
| Railway | Hosting, Postgres, Valkey, documents bucket | needed | needed | **[Owner]** (B7: plan) |
| Offsite backup provider | Backup bucket, not Railway | needed | needed | **[Owner]** choose |
| GitHub | Code, CI, GHCR | done (repo) | done | Owner |
| Cloudflare | Pages, Turnstile, DNS (optional), Web Analytics | needed | needed | **[Owner]** |
| Sentry (EU) | API and admin errors; one project each per environment | needed | needed | **[Owner]** |
| Tailscale | Admin access, only if admin option B | maybe | maybe | **[Owner]** (decision 7) |
| Meta WhatsApp Cloud API | Sign-in codes | test number | verified business, approved template | **[Owner]** (B2) |
| SMS provider with DLT | Code fallback, SMS Retriever | optional | before public launch | **[Owner]** (B2) |
| Google Cloud | Play Integrity service account | needed | needed | **[Owner]** (B1) |
| Google Play Console | Distribution | internal testing | production track | **[Owner]** (B4) |
| Identity provider | ID and selfie liveness, or the reviewer-only decision | — | needed | **[Owner]** (B3) |
| Razorpay | Payments | test keys | live keys, webhook, monthly plan ID | KYC done (2026-12-04) |
| Chat workspace | Alert channel (separate for production) | needed | needed | **[Owner]** |

### 5.2 Production configuration

Each Railway service's variables, with comments, are in `infra/railway/` (`api`, `admin`, `valkey`, `backup`). They
use the app's own names, for example `Billing__TermsVersion`. `docs/railway.md` maps them to the Compose names
used locally and in older docs. Set each on its service, and **use different values from staging**. Generate random
secrets with `openssl rand -base64 32`.

| Group | Variables (Railway names) | Note |
| --- | --- | --- |
| Data | `ConnectionStrings__Postgres`, `ConnectionStrings__Redis` | Built from reference variables to `postgres` and `valkey`; private network only |
| Internal | `InternalApi__Key` (api); the admin's `AdminApi__InternalKey` references it | Rotate together |
| Admin seed | `Admin__Seed__Email`, `Admin__Seed__Password` | Clear the password after the first admin signs in |
| Auth | `Auth__JwtSigningKey`, `Otp__Pepper`, `Otp__UseFakeSender=false`, `Attestation__Mode=play-integrity` | Startup refuses a fake sender |
| WhatsApp | `WhatsApp__ApiVersion`, `__PhoneNumberId`, `__AccessToken`, `__TemplateName` | B2 |
| Documents | `Documents__Bucket`, `__ServiceUrl`, `__Region`, `__AccessKey`, `__SecretKey` (from the Railway bucket), `Documents__MasterKeys__k1` | Only the api gets them |
| Verification | `Verification__IdentityProvider` | B3 |
| Chat at rest | `Messages__Keys__m1` | |
| Support | `Support__ResponseHours=24`, `Support__EscalationOwnerStaffId` | Staff ID after the admin creates staff |
| Billing | `Billing__Gateway=razorpay`, `Billing__KeyId`, `__KeySecret`, `__WebhookSecret`, `__MonthlyGatewayPlanId`, `__Plus*PricePaise`, `Billing__TermsVersion=2` | Live keys only in production. Terms version 2 since iOS-3 (`docs/billing/plan-terms.md`) |
| Apple purchase (iOS) | `AppleStore__Enabled`, `__BundleId`, `__AcceptSandbox`, `__Products__plus_month`, `__Products__plus_week` | No secret. In App Store Connect, set the server notification URL (version 2) to `https://<api>/v1/billing/apple/notifications` (`docs/billing/apple-iap.md`) |
| Pilot flags | `Features__PaidPlans=false`, `Features__FreePlusForAll=true`, `Features__FreePlusUntil` | Set the end date 8 weeks after the first real members join (I-Q2) |
| App control | `AppStatus__MinAppVersion`, `AppStatus__Maintenance`, `AppStatus__MaintenanceUntil` | `docs/deploy.md`, "Maintenance and forcing an update" |
| Backups (backup service) | `BACKUP_AGE_RECIPIENT`, `BACKUP_KEEP_DAYS`, `RCLONE_REMOTE`, `RCLONE_CONFIG_OFFSITE_*`, `PG*` references | The `age` private key stays offline |
| Observability | `Sentry__Dsn` (api, admin), `Alerts__WebhookUrl`, `Alerts__Environment=production` | |
| Site | `Turnstile__SecretKey`, `Cors__SiteOrigins__0` | |
| Retention | `StaffAudit__IpRetentionDays=365`, `Retention__AccountingRecordsYears=8` | **[Counsel]** and the CA confirm |

**GitHub secrets and variables:**

| Environment | Name | Kind |
| --- | --- | --- |
| `staging` | `RAILWAY_TOKEN` (Railway project token for staging) | secret |
| `staging` | `STAGING_API_URL`; `STAGING_ADMIN_URL` empty unless the admin gets a public domain | variables |
| `production` | `RAILWAY_TOKEN` (project token for production, secret); `PRODUCTION_API_URL` (variable); required reviewers on | secret and variable |
| `android-release` | `ANDROID_UPLOAD_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD` | secrets |
| `ios-release` | `APP_STORE_CONNECT_API_KEY_P8`, `APP_STORE_CONNECT_KEY_ID`, `APP_STORE_CONNECT_ISSUER_ID` (secrets); `APPLE_TEAM_ID`, `APP_STORE_ID`, `SITE_URL`, `PRODUCTION_API_URL`, `STAGING_API_URL` (variables) | `docs/ios-release.md` |
| repository | `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` (secrets) and `CLOUDFLARE_PAGES_PROJECT` (variable), if CI deploys the site | optional |

**Cloudflare Pages build variables:** `PUBLIC_API_URL`, `PUBLIC_SITE_URL`, `PUBLIC_TURNSTILE_SITE_KEY`,
`PUBLIC_CF_ANALYTICS_TOKEN`, `PUBLIC_CONTACT_EMAIL`.

### 5.3 Key custody

| Key | Who holds it | Where |
| --- | --- | --- |
| `age` backup private key | **[Owner]** plus one named deputy | Offline, two separate places, never on the server |
| Play upload key | **[Owner]** | Password manager plus an offline copy. Turn on Play App Signing, so Google holds the app-signing key and a lost upload key can be reset. |
| Document master key, message key | Railway variables on the api service | Copy them to a password manager. **Losing them makes the encrypted data unreadable.** KMS or Vault is a later step. |
| Seed admin password | Used once | Clear it from the admin service's variables after the first sign-in |
| Railway project tokens | GitHub environment secrets | One per environment; rotate if anyone with access leaves |

---

## 6. Security and privacy gates

The full sign-off list is `docs/security/checklist.md` (M8). Before real members arrive:

1. Every item in the checklist is ticked against **production**, not local. That covers:
   - TLS;
   - public networking only on the api's port 8080 (and the admin, if option A or A+ is chosen);
   - no public networking or TCP proxy on postgres, valkey or backup;
   - `/admin/...` returns 404 on the public host.
2. Sentry: send-default-PII is off, and a test event shows no phone, token or body (`docs/observability.md`).
3. Backups: one nightly run has uploaded, and **a restore drill has passed against production's dump**
   (`docs/ops/backup-restore.md`). `release-check.sh` fails without a recent drill.
4. Admin: the seed admin has enrolled an authenticator. Reviewers and support have their own accounts with the
   right role. Production admin access is decided and set up before reviewers start (`docs/railway.md` section 6).
5. Database: a separate migration-owner role from the runtime role is planned but not done. **[Owner]** decide
   whether it's needed before launch or the first months after.
6. Data location: production data is in Singapore (Railway, decision 2026-12-09); the backup copy is wherever the
   offsite provider is; Sentry EU is the declared exception. The privacy page and the promo site say exactly that
   (B6), worded by counsel.

---

## 7. Google Play release

| Step | Detail | Who |
| --- | --- | --- |
| Developer account | Organisation account, with D-U-N-S if Play asks for it for your company | **[Owner]** |
| App identity | Final name, `applicationId` (permanent), category (Dating or Lifestyle), support email | **[Owner]** |
| Signing | Create the upload key. Turn on Play App Signing. Put the key in the `android-release` secrets. | **[Owner]** |
| Build | Run the `release` workflow, target `android`, with a higher build number. Keep the R8 mapping and Dart symbols privately. | Engineering |
| Store listing | Texts in `docs/store/listing.md`; artwork and icon (designer?); screenshots from demo accounts only | **[Owner]** |
| Data safety | Draft in `docs/store/data-safety.md` | **[Counsel]** |
| Account deletion on the web | Play requires a web route. Recommended: a page on the promo site that explains in-app deletion, plus a support contact. | **[Owner]** decide, then **[Build]** the site page |
| Reviewer access | Play reviewers have no Indian SIM. A demo account with a fixed code for one reviewer number? This is a security trade-off. | **[Owner]** decide, then **[Build]** |
| Dating-app policy | Check Play's current rules for dating apps before submitting | **[Owner]** |
| Play Billing | In-app digital subscriptions need Play Billing. Razorpay is allowed only **alongside** it as user choice. Not needed while Plus is free. | **[Owner]** decide before paid plans; then a milestone of **[Build]** |
| Tracks | Internal testing (10 testers) → closed testing (pilot) → production | |

---

## 8. Legal, tax and policy

**[Counsel]** items, collected from `docs/open-questions.md`. None blocks a staging deploy; the first four block
the public launch.

1. **Privacy policy:** the `/privacy` page is a factual draft, and counsel must finish it. Consent wording and
   purpose limits under DPDP. The internal privacy notice for staff (IP logging).
2. **Retention periods:**
   - staff IPs, 365 days;
   - support tickets, 12 months;
   - backups, 14 days;
   - waitlist entries;
   - payment records of deleted accounts, a placeholder of 8 years (**the CA**).
3. **Breach response:** timelines, roles and contacts (`docs/security/breach-response.md`).
4. **Data safety answers** for Play.
5. **Before charging:**
   - the refund table and the 48-hour window for unwanted renewals (consumer and RBI e-mandate rules);
   - GST invoices (are Razorpay's enough? Ask the CA);
   - Play's payments policy for Razorpay.
6. **Trademark** clearance for the final name.

---

## 9. Operations readiness

| Area | Ready in code | To do before launch |
| --- | --- | --- |
| Runbook | `docs/ops/runbook.md`: reviewers, support, admins, alert responses | **[Owner]** names: admin on duty, engineer on call, escalation owner. Keep them out of Git. |
| Alerts | `AlertsJob` every 5 minutes; "Send test alert" in the admin | Create the channel, set `ALERT_WEBHOOK_URL`, and press Send test alert after deploy |
| Daily health report | 08:00 IST, to the channel and the admin | Confirm the thresholds (for example, when to add a second moderator) |
| Uptime | — | Set up the external monitor: `/health/ready` every minute, alert after 2 failures; promo site every 5 minutes |
| Backups | Nightly encrypted dump, monthly drill script | First drill on production; then the first Monday of each month |
| Support | Tickets with a 24-hour promise, escalation job | Name the escalation owner; set the support email or WhatsApp |
| Reviewers | Verification queue, reasons, appeals | Train and audit reviewers (spec); agree a review-time target (B10 copy) |
| Releases | `release-check.sh`: login and OTP, message history, photo upload, payment, restore test | Run before every release that touches those areas |
| Rollback | Every image is tagged `sha-<commit>`; migrations go forward only | Run the release workflow again with the previous sha |
| Maintenance | `APP_MAINTENANCE`, `APP_MIN_VERSION` | Practise once on staging |

---

## 10. The order to do it in

Each phase can start only when the one before it is done. The **[Owner]** items in phase 0 have the longest lead
times (Meta verification, Play account, DLT), so start them first.

### Phase 0: decisions and long-lead accounts (start now)
1. Product name, domain and `applicationId` (B4, B5).
2. Railway plan (B7), admin access option, and the offsite backup provider (`docs/railway.md` section 8). Brief
   counsel on the Singapore data location (B6).
3. Start Meta business verification and the WhatsApp template approval (B2).
4. Open the Play Console developer account and a Google Cloud project (B1, B4).
5. Decide B3: an identity provider, or the reviewer-only mode for the pilot.
6. Decide SMS fallback for launch, or WhatsApp only.
7. Brief counsel and the CA on the section 8 list.

### Phase 1: staging (1 to 2 days once the Railway plan is settled)
1. Create the Railway project, the `staging` environment and its services (`docs/railway.md`, section 7). Check
   every **[Verify]** item there on staging and correct the doc.
2. Set up the GitHub environments and `RAILWAY_TOKEN`. Push to `main`, and watch `deploy-staging` go green.
3. Sign in to the admin (as decided in section 6 of `railway.md`). Enrol the authenticator and create reviewer and
   support accounts.
4. Cloudflare Pages for the site, with Turnstile staging keys.
5. Staging documents bucket; Razorpay test keys and webhook. First backup to the offsite bucket and a first drill.
6. **Re-run the load test against staging** and size production from it.

### Phase 2: build the blockers (on staging)
1. Play Integrity verification (B1), tested with an internal-testing build.
2. The B3 outcome: a provider integration, or the reviewer-only mode with its spec and doc update.
3. The SMS sender, if chosen (B2).
4. The web account-deletion page, and the Play reviewer access, as decided.
5. Optional, if approved: Sentry for Flutter, FCM push, `connectivity_plus` (K-Q1).

Each ships as a small slice with tests, docs and OpenAPI, as usual.

### Phase 3: production (1 to 2 days)
1. Create the production environment's services, the documents bucket, the offsite backup bucket and DNS
   (`docs/railway.md`).
2. Every secret new (section 5.2), including a production-only Railway project token. B6 copy changed and live.
3. Run the `release` workflow to production. The smoke test confirms the version.
4. Security gates (section 6): checklist ticked, Sentry test event, test alert, first backup, **first restore
   drill**.
5. Uptime monitor on.

### Phase 4: Play and the pilot
1. Signed bundle to **internal testing**. Ten internal testers run `docs/ops/pilot-dry-run.md` against
   production, with real phones and real WhatsApp codes.
2. Store listing, Data safety and the deletion URL complete. Then **closed testing** with pilot members in
   Hyderabad and Visakhapatnam.
3. When the first real members join, set `FEATURE_FREE_PLUS_UNTIL` to 8 weeks later. The `pilot-ending` reminder
   then runs by itself.
4. Daily: health report, verification queue, reports within 24 hours, tickets within 24 hours.

### Phase 5: before paid plans
1. Play Billing alongside Razorpay (decision and build).
2. Counsel and CA sign-off on refunds, GST and records.
3. A test payment on staging, then `FEATURE_PAID_PLANS=true` and `FEATURE_FREE_PLUS_FOR_ALL=false` in production.

---

## 11. Launch-day checklist

- [ ] `release-check.sh` passes, with a restore drill in the last 31 days.
- [ ] `/v1/status` on production shows the expected `sha-…`, with `maintenance: false` and `minAppVersion` empty.
- [ ] `https://api.<domain>/admin/v1/ping` returns 404 from the internet.
- [ ] The admin opens only the way section 6 of `docs/railway.md` decided, and sign-in asks for the authenticator code.
- [ ] Railway: no public networking on postgres, valkey, backup or port 8081; the Postgres TCP proxy is off.
- [ ] The promo site and privacy page state the real data location (B6).
- [ ] Sign-in by WhatsApp works on a real phone, and the code arrives in English and Telugu.
- [ ] Verification: upload a sample document, the reviewer approves it, and the document is gone from the bucket.
- [ ] Two verified test accounts can like, match, chat, and open the Reveal Ladder.
- [ ] Report and block work; the outcome shows within 24 hours.
- [ ] Account deletion completes within 24 hours, and the account is gone.
- [ ] Send test alert reaches the production channel. The uptime monitor is green.
- [ ] Sentry receives a test event with nothing personal in it.
- [ ] The plan screen shows "Plus is free for everyone", with checkout closed.
- [ ] The Telugu copy has had its native-speaker review.

---

## 12. Your decisions, in one list

| # | Decision | Blocks |
| --- | --- | --- |
| 1 | Product name, domain, `applicationId` | Everything public |
| 2 | Railway plan: Pro, or public images (B7); offsite backup provider | Staging |
| 3 | B3: identity provider, or reviewer-only verification for the pilot | Production |
| 4 | SMS fallback at launch, or WhatsApp only | Public launch |
| 5 | Web account deletion approach; Play reviewer access | Play submission |
| 6 | Alert channel tool and members; uptime monitor choice | Production |
| 7 | Admin access on Railway: public domain behind sign-in, plus Cloudflare Access, or Tailscale (`docs/railway.md` section 6) | Reviewers starting |
| 14 | Data location wording and the DPDP view on Singapore (B6) | Production |
| 8 | Backup retention (14 days?); accept a 24-hour recovery point, or add WAL archiving | Production |
| 9 | Key custody: `age` key and Play upload key holders | Production |
| 10 | Escalation owner, on-call and admin-on-duty names | Pilot |
| 11 | Sentry for the app; FCM push; offline banner (K-Q1) | Optional |
| 12 | Play Billing alongside Razorpay | Paid plans |
| 13 | J-Q3 (reports after the reported member is deleted); review-time target; gender options; city list | Pilot polish |

Every item is also tracked, with its context, in `docs/open-questions.md`.
