# Hosting on Railway

**For:** the owner and whoever sets up and runs the servers.
**Decision 2026-12-09 (owner):** staging and production run on Railway in the **Southeast Asia (Singapore)**
region. Railway has no India region (its regions page, read 2026-12-09, lists California, Virginia, Amsterdam and
Singapore). This replaces the earlier plan of Coolify on an India-region VPS. The data-location rule in CLAUDE.md was
changed the same day. See "Before production" at the end for what this decision still needs.

Each claim about Railway below is either from Railway's docs (read 2026-12-09) or marked **[Verify]**. A
**[Verify]** item is something I could not confirm in the docs. Check it in the dashboard the first time you set
up staging, and correct this page.

## Staging as built (2026-12-09)

The project `second-chapter` has two environments, `production` (empty) and `staging`. Staging runs:

| Service | State | Notes |
| --- | --- | --- |
| `Postgres` | Online, Singapore | Template image pinned to `postgres-ssl:17`. Fresh password, generated at setup and never shown. |
| `valkey` | Online, Singapore | Password enforced: the API's readiness check passes with it. |
| `api` | Online, Singapore, `https://api-staging-d003a2d8.up.railway.app` (port 8080) | The pre-deploy migration ran (31 s). The smoke test passed: version `sha-73fd7cc`, `/admin/v1/ping` 404, edge `sin1`. |
| `admin` | Online, Singapore, no domain | Health check `/health/live` (fixed 2026-12-09, see "Found while building"). No staff exist: seed email and password not set. |
| `backup` | Configured, offline | Start command `backup-now`, restart Never. Age public key set 2026-12-10; R2 provider, region `auto` and `RCLONE_REMOTE=offsite:secondchapter-backups-staging` set. Waiting for the R2 bucket, its endpoint and token; then a first run and the cron schedule. |
| bucket `documents` | Created by the owner in the dashboard, Singapore. Connected to `api`. | Keys reset after a screenshot showed them; the new ones went straight into the api's variables. Write, list and delete tested. 45-day rule on `verification/` applied. |

Secrets were generated straight into Railway variables and appear nowhere else: Postgres and Valkey passwords,
`InternalApi__Key`, `Otp__Pepper`, `Auth__JwtSigningKey`, `Documents__MasterKeys__k1` and `Messages__Keys__m1`.
**[Owner]** copy the document and message keys from the api service into the password manager.

### Found while building

- **The Postgres template defaults to version 18**, and every new service lands in **EU West (Amsterdam)**. Set the
  image to `ghcr.io/railwayapp-templates/postgres-ssl:17` and the region to Singapore **before** the first start.
  The data folder and the password are fixed on first start, so changing them later means a new volume. Do the
  same for production.
- **The template's service is named `Postgres`** (capital P). Its private name is still `postgres.railway.internal`.
  References are `${{Postgres.PGHOST}}` and so on; the env examples use that.
- **`railway redeploy` repeats the latest deployment *with that deployment's settings*.** A setting changed through
  the API, such as region or pre-deploy command, only takes effect on a **new** deployment. That's the API's
  `serviceInstanceDeployV2`, or a deploy from the dashboard.
  - **With a project token, `railway redeploy --service admin` answered "No deployment found for service"** (first
    CI run, 2026-12-09) although admin had a successful deployment. The same command worked with a user login.
  - So the workflows don't use the CLI. `infra/scripts/railway-deploy.sh` calls the GraphQL API with the project
    token (header `Project-Access-Token`): it reads the environment from the token, finds each service by name,
    starts a fresh deployment with `serviceInstanceDeployV2`, and waits for `SUCCESS`. A service that has never been
    deployed (today: `backup`) is skipped with a notice. Tested on staging 2026-12-09 with a temporary project token,
    deleted afterwards: api and admin deployed, backup skipped.
- **`railway environment edit -s <service> <path> <value>` applied nothing** ("No changes to apply") in CLI 4.30
  and 5.79. Settings were set with the public GraphQL API (`serviceInstanceUpdate`) instead.
- **The admin's `/health/live` answers 302 (to the login page).** The admin's fallback authorization policy also
  covers the health endpoints. Docker's health check and `smoke.sh` use `curl -f`, which counts a 302 as success,
  so it never showed.
  - Fixed 2026-12-09: `.AllowAnonymous()` on both health endpoints, a test in each app, and `smoke.sh` now
    requires a 200 from the admin.
  - The admin's Railway health check is `/health/live` again.
- **Volume deletes are slow or don't finish.** Two empty, detached volumes from the first attempt
  (`postgres-volume`, `postgres-volume-KtkX`) are still listed after the deletes reported success. Delete them in
  the dashboard if they stay.
- **Railway's API shows volume backups and point-in-time restore** (`volumeInstanceBackupCreate`,
  `volumeInstancePITRRestore`). **[Verify]** the plan and price. That could answer the WAL-archiving question, as
  an extra layer under the offsite backups.

Answered [Verify] items:
- the public domain targets port 8080 (`railway domain -p 8080`);
- the API listens on `[::]:8080` and `[::]:8081`, IPv6 included;
- the private names resolve, and the Postgres variable names are as assumed;
- the Valkey start command works;
- the bucket accepts path-style and virtual-host addressing, and supports lifecycle rules.

Still open:
- the admin reaching `api.railway.internal:8081` (needs a staff sign-in);
- `X-Forwarded-For`;
- cron behaviour;
- sticky sessions.

---

## 1. Layout

One Railway project, `second-chapter`, with two environments: `staging` and `production`. Each environment has
its own private network: "Each environment has its own isolated network" (Railway docs). Staging can never reach
production's database.

```text
                 Members (Android, iPhone)                 Visitors
                          │ HTTPS                              │ HTTPS
                          ▼                                    ▼
             api.<domain>  (Railway public domain → :8080)   <domain> on Cloudflare Pages
                          │
 ┌──────────── Railway environment (staging or production), region Singapore ─────────────┐
 │  api       image second-chapter-api:<env tag>   1 replica                               │
 │            :8080 public  ── :8081 internal only (/admin/v1), no domain                 │
 │            pre-deploy: dotnet SecondChapter.Api.dll migrate                            │
 │  admin     image second-chapter-admin:<env tag> → http://api.railway.internal:8081     │
 │  postgres  Railway PostgreSQL, with a volume. No public TCP proxy.                     │
 │  valkey    image valkey/valkey:8-alpine, no volume, no domain                          │
 │  backup    image second-chapter-backup:<env tag>, cron 30 20 * * * (UTC), exits       │
 └───────┬──────────────────────────────────────────────────────────┬─────────────────────┘
         │ S3 API (public endpoint, keys)                           │ S3 API (rclone)
         ▼                                                          ▼
  Railway bucket "documents" (private)                Offsite backup bucket at ANOTHER provider
```

| Service | Source | Public domain | Private name | Volume |
| --- | --- | --- | --- | --- |
| `api` | `ghcr.io/websabre/second-chapter-api:<tag>` | yes, port **8080 only** | `api.railway.internal` | none |
| `admin` | `ghcr.io/websabre/second-chapter-admin:<tag>` | **owner decision**, section 6 | `admin.railway.internal` | none |
| `Postgres` | Railway's PostgreSQL template, image `postgres-ssl:17` | **none**, and no TCP proxy | `postgres.railway.internal` | yes |
| `valkey` | `valkey/valkey:8-alpine` | none | `valkey.railway.internal` | none (cache only) |
| `backup` | `ghcr.io/websabre/second-chapter-backup:<tag>` | none | — | none |
| bucket `documents` | Railway bucket, private | — (buckets are reached over the public S3 endpoint with keys) | — | — |

`<tag>` is `staging` in the staging environment and `production` in production. Only the workflows move these
tags (section 4).

**Name the services exactly as above.** The private DNS names, the reference variables and the CLI commands in the
workflows all use these names.

---

## 2. Service settings

### api

| Setting | Value | Why |
| --- | --- | --- |
| Source | Docker image `ghcr.io/websabre/second-chapter-api:staging` (or `:production`) | Built and tested by CI |
| Registry credentials | A GitHub token with **only** `read:packages` (section 7) | Private image |
| Region | Southeast Asia (Singapore) | Decision 2026-12-09 |
| Replicas | **1** | See "Why one replica" below |
| Pre-deploy command | `dotnet SecondChapter.Api.dll migrate` | Section 3 |
| Pre-deploy timeout | 600 seconds | A migration that takes longer should be planned |
| Public networking | Generate a domain, target port **8080**. Then add `api.<domain>` as a custom domain. | |
| Healthcheck path | `/health/ready` | Checks Postgres and Valkey |
| Variables | `infra/railway/api.env.example` | |
| Restart policy | On failure | |

**Never give port 8081 a domain or a TCP proxy.** The admin endpoints listen there, and they rely on staying on the
private network plus `INTERNAL_API_KEY`. Two layers protect them on the public domain:
- the public domain routes only to 8080, where the `/admin/v1` routes don't exist;
- the smoke test checks that `https://api.<domain>/admin/v1/ping` returns 404 after every deploy.

**[Verify]** Whether Railway routes the public domain by its target port, or by the `PORT` variable. The API
listens on 8080 and 8081 (`ASPNETCORE_HTTP_PORTS` in its Dockerfile). Set `PORT=8080` on the service as well, so
both rules land on 8080. Then check that `https://<domain>/health/live` answers.

#### Why one replica

Keep `api` at one replica. Here is what a second replica would break today:
- **SignalR chat.** The app connects in two steps: a negotiate request, then the connection. Both must reach the same
  server. With two replicas and no sticky sessions, the two requests can land on different replicas, and the chat
  connection fails. The Valkey backplane only shares messages between servers that already have their connections.
  - **[Verify]** whether Railway offers sticky sessions; the docs I read don't mention them.
  - The fix, when we need it, is to have the app skip negotiation and use WebSockets only. That is an app change
    and is not part of this one.
- **Rate limits.** The general request limiter lives in memory (`Program.cs`: "In memory, single instance in the
  pilot"). Two replicas would double every limit.
  - The OTP limits are in Valkey, so they would not double.
- **Database connections.** The API (40), Hangfire (10) and the admin pools are sized for one API process under
  Postgres's 100 connections.
- **Hangfire is not the reason.** It stores its jobs in Postgres and takes distributed locks, so it would run
  correctly on two replicas. It's named here because people often assume it needs one replica.

**During a deploy, two API containers do run at once for a short while** (the old one and the new one). That is
safe:
- Hangfire's locks hold.
- Chat clients reconnect on their own.
- Migrations are written to be forward-only and compatible with the version still running (section 3).

### admin

| Setting | Value |
| --- | --- |
| Source | `ghcr.io/websabre/second-chapter-admin:<tag>` (same registry credentials) |
| Region | Singapore |
| Replicas | 1 (Blazor Server keeps each staff session in memory) |
| Public networking | Section 6; **owner decision** |
| Healthcheck path | `/health/live` |
| Variables | `infra/railway/admin.env.example` |

The admin reaches the API only through `AdminApi__BaseUrl=http://api.railway.internal:8081/`, with
`AdminApi__InternalKey` set to the same `INTERNAL_API_KEY` as the API.

**[Verify]** private networking needs the server to accept IPv6. ASP.NET Core's `ASPNETCORE_HTTP_PORTS` binds every
address, IPv6 included, so the API needs no change. Check it once from the admin's Operations page, or with
`railway ssh` into the admin and `curl http://api.railway.internal:8081/health/live`.

### postgres

- Use Railway's PostgreSQL template, in Singapore, with its volume. The app needs **PostgreSQL 17**. The template
  defaults to 18, so set its image to `ghcr.io/railwayapp-templates/postgres-ssl:17` before the first start.
  `pg_dump` in the backup image is version 17 and cannot dump a newer server. The service is named `Postgres`.
- **Leave public networking (the TCP proxy) off.** CLAUDE.md: no public database port. A restore uses it only for
  minutes (section 5); then remove it again.
- Volumes "follow the region of the service to which they are attached" (Railway docs). Moving region later means
  migrating the volume, with downtime.

### valkey

| Setting | Value |
| --- | --- |
| Source | Docker image `valkey/valkey:8-alpine` (BSD-3-Clause) |
| Start command | `/bin/sh -c 'exec valkey-server --save "" --appendonly no --requirepass "$VALKEY_PASSWORD"'` |
| Variables | `VALKEY_PASSWORD` (secret, `openssl rand -hex 32`) |
| Public networking | none |

- No volume. Valkey holds OTP hashes, rate-limit counters and the chat backplane, all short-lived, the same as in
  the compose stack.
- A password is new compared with compose. It's defence in depth on the private network and changes nothing in
  the app: the connection string carries it (`api.env.example`).
- **[Verify]** whether Railway runs a custom start command through a shell. The `/bin/sh -c` above works either way.
  If `valkey-cli -a "$VALKEY_PASSWORD" ping` from `railway ssh` answers PONG, it worked.

### backup (cron)

| Setting | Value |
| --- | --- |
| Source | `ghcr.io/websabre/second-chapter-backup:<tag>` |
| Start command | `/usr/local/bin/entrypoint.sh backup-now` |
| Cron schedule | `30 20 * * *` (UTC, so 02:00 IST) |
| Restart policy | **Never.** A failed backup should alert, not loop. |
| Variables | `infra/railway/backup.env.example` |

- Railway cron services "are expected to execute a task, and terminate as soon as that task is finished" (Railway
  docs). `backup-now` dumps, encrypts, uploads, prunes, and exits.
- The image's own crond mode (`entrypoint.sh schedule`) is for the compose stack and isn't used here.
- Railway skips a run while the previous one is still going, and "does not guarantee execution times to the minute".
- The start command works whether Railway replaces the image's entrypoint or only its command: in the second case,
  `entrypoint.sh` runs itself with `backup-now`.
- Files written to `/backups` in the container are thrown away when it exits. The copy that counts is the offsite
  one.

#### Offsite bucket on Cloudflare R2 (owner decision 2026-12-10)

One bucket and one token per environment. The token can reach only its own bucket.

1. Cloudflare dashboard → **R2 Object Storage** → **Create bucket**. Name `secondchapter-backups-staging` (later
   `-production`), location **Automatic** with hint **Asia-Pacific**, storage class Standard. Don't connect a
   domain or turn on public access.
2. In the bucket → **Settings** → **Object lifecycle rules** → add a rule that deletes objects after **30 days**.
   `backup.sh` already prunes after `BACKUP_KEEP_DAYS` (14); the rule is a backstop if pruning ever fails.
3. R2 overview → **Manage R2 API tokens** (API → Manage API tokens) → **Create API token**: permission **Object
   Read & Write**, **Apply to specific buckets only** → that one bucket, TTL forever. Cloudflare shows the
   **Access Key ID** and **Secret Access Key** once.
4. In Railway → staging → `backup` → **Variables**, set them yourself, without sending them anywhere else:
   - `RCLONE_CONFIG_OFFSITE_ACCESS_KEY_ID`, `RCLONE_CONFIG_OFFSITE_SECRET_ACCESS_KEY` (secrets);
   - `RCLONE_CONFIG_OFFSITE_ENDPOINT=https://<account id>.r2.cloudflarestorage.com` (the account ID is on the R2
     overview page; it isn't a secret).
   Already set: `RCLONE_CONFIG_OFFSITE_PROVIDER=Cloudflare`, `RCLONE_CONFIG_OFFSITE_REGION=auto`,
   `RCLONE_REMOTE=offsite:secondchapter-backups-staging`, `BACKUP_AGE_RECIPIENT`.
5. Deploy `backup` once, check that `sc-<timestamp>.dump.age` and its manifest appear in the bucket, then set the
   cron schedule `30 20 * * *` and run the first restore drill (`infra/scripts/railway-restore.sh drill`).

The age key: one per environment, made with `age-keygen` on the owner's laptop. Only the public line goes to
Railway. Version 1.4 makes a post-quantum key (`age1pq1…`, about 2,000 characters), which needs age 1.3 or later to
decrypt; the backup image and Homebrew both have 1.4.0. Staging's key was tested end to end on 2026-12-10 (encrypt
in the image, decrypt on the laptop).

### bucket: documents

- One **private** Railway bucket per environment, in Singapore. "You aren't able to change your region after you
  create your bucket" (Railway docs). Railway encrypts bucket data at rest, and the app also encrypts each object
  before upload with `DOCUMENTS_MASTER_KEY_K1`.
- Copy the endpoint, bucket name, access key and secret key from the bucket's credentials into the API's variables
  (`api.env.example`). Only the API gets them.
- **Addressing (tested 2026-12-09):**
  - The endpoint is `https://t3.storageapi.dev` and the region is `auto`.
  - Railway says the URL style is `virtual-host`, but path style works too. The app keeps its default (path style),
    with no setting needed.
- **Lifecycle rules work (applied to staging 2026-12-09).**
  - The backstop rule `verification-backstop-45d` expires objects under `verification/` after 45 days. Photos under
    `photos/` are untouched; a bucket-wide rule would delete them.
  - Production: apply the same rule after creating its bucket (section 7, step 4).

#### Connecting a bucket to the api service

1. Railway dashboard → project `second-chapter` → the environment → the `documents` bucket → **Credentials**.
2. On the **api** service's Variables tab, set these from the Credentials tab:

   | Variable | Value |
   | --- | --- |
   | `Documents__Bucket` | Bucket Name |
   | `Documents__ServiceUrl` | Endpoint URL |
   | `Documents__Region` | Region (`auto`) |
   | `Documents__AccessKey` | Access Key ID |
   | `Documents__SecretKey` | Secret Access Key |

   Paste the keys straight from the dashboard into the variable; never into chat, a ticket or a screenshot.
3. Deploy the api service (Deploy on the staged changes). `/health/ready` should stay Healthy.
4. **If a key is ever exposed,** open the bucket's Credentials and reset them, then repeat step 2 with the new
   values. Nothing else uses these keys.

### Variable names

On Railway, each service gets the app's own configuration names, for example `AppStatus__Maintenance`. There's no
Compose file in between to rename them.

Other docs, and the local stack (`infra/docker-compose.yml`, `infra/env/local.env.example`), still use the Compose
names. This table maps them:

| Compose name (local, other docs) | Railway variable |
| --- | --- |
| `INTERNAL_API_KEY` | `InternalApi__Key` (api), `AdminApi__InternalKey` (admin) |
| `OTP_PEPPER`, `OTP_USE_FAKE_SENDER`, `JWT_SIGNING_KEY`, `ATTESTATION_MODE` | `Otp__Pepper`, `Otp__UseFakeSender`, `Auth__JwtSigningKey`, `Attestation__Mode` |
| `WHATSAPP_API_VERSION`, `_PHONE_NUMBER_ID`, `_ACCESS_TOKEN`, `_TEMPLATE_NAME` | `WhatsApp__ApiVersion`, `__PhoneNumberId`, `__AccessToken`, `__TemplateName` |
| `DOCUMENTS_BUCKET`, `DOCUMENTS_S3_URL`, `_S3_REGION`, `_S3_ACCESS_KEY`, `_S3_SECRET_KEY` | `Documents__Bucket`, `__ServiceUrl`, `__Region`, `__AccessKey`, `__SecretKey` |
| `DOCUMENTS_MASTER_KEY_K1`, `DOCUMENTS_CURRENT_KEY_ID` | `Documents__MasterKeys__k1`, `Documents__CurrentKeyId` |
| `VERIFICATION_IDENTITY_PROVIDER` | `Verification__IdentityProvider` |
| `MESSAGES_KEY_M1` | `Messages__Keys__m1` |
| `SUPPORT_RESPONSE_HOURS`, `SUPPORT_ESCALATION_OWNER_STAFF_ID` | `Support__ResponseHours`, `Support__EscalationOwnerStaffId` |
| `BILLING_GATEWAY`, `RAZORPAY_KEY_ID`, `RAZORPAY_KEY_SECRET`, `RAZORPAY_WEBHOOK_SECRET`, `RAZORPAY_MONTHLY_PLAN_ID` | `Billing__Gateway`, `__KeyId`, `__KeySecret`, `__WebhookSecret`, `__MonthlyGatewayPlanId` |
| `PLUS_MONTH_PRICE_PAISE`, `PLUS_WEEK_PRICE_PAISE`, `BILLING_TERMS_VERSION` | `Billing__PlusMonthPricePaise`, `__PlusWeekPricePaise`, `__TermsVersion` |
| `APPLE_IAP_ENABLED`, `APPLE_BUNDLE_ID`, `APPLE_ACCEPT_SANDBOX`, `APPLE_PRODUCT_PLUS_MONTH`, `_WEEK` | `AppleStore__Enabled`, `__BundleId`, `__AcceptSandbox`, `__Products__plus_month`, `__Products__plus_week` |
| `FEATURE_PAID_PLANS`, `FEATURE_FREE_PLUS_FOR_ALL`, `FEATURE_FREE_PLUS_UNTIL`, `FEATURE_EXTRA_SUGGESTIONS`, `FEATURE_REPLY_GUARANTEE` | `Features__PaidPlans`, `__FreePlusForAll`, `__FreePlusUntil`, `__ExtraSuggestions`, `__ReplyGuarantee` |
| `APP_MIN_VERSION`, `APP_MAINTENANCE`, `APP_MAINTENANCE_UNTIL` | `AppStatus__MinAppVersion`, `__Maintenance`, `__MaintenanceUntil` |
| `ALERT_WEBHOOK_URL`, `ALERT_ENVIRONMENT` | `Alerts__WebhookUrl`, `Alerts__Environment` |
| `SENTRY_DSN_API`, `SENTRY_DSN_ADMIN` | `Sentry__Dsn` on each service |
| `TURNSTILE_SECRET_KEY`, `SITE_ORIGIN` | `Turnstile__SecretKey`, `Cors__SiteOrigins__0` |
| `STAFF_IP_RETENTION_DAYS`, `RETENTION_ACCOUNTING_RECORDS_YEARS` | `StaffAudit__IpRetentionDays`, `Retention__AccountingRecordsYears` |
| `ADMIN_SEED_EMAIL`, `ADMIN_SEED_PASSWORD` | `Admin__Seed__Email`, `Admin__Seed__Password` (admin) |
| `POSTGRES_*` | `ConnectionStrings__Postgres`, built from the Postgres service's reference variables |
| `BACKUP_RCLONE_REMOTE`, `BACKUP_S3_URL`, `_REGION`, `_ACCESS_KEY`, `_SECRET_KEY` | `RCLONE_REMOTE`, `RCLONE_CONFIG_OFFSITE_ENDPOINT`, `_REGION`, `_ACCESS_KEY_ID`, `_SECRET_ACCESS_KEY` (backup) |
| `GHCR_OWNER`, `IMAGE_TAG`, `ADMIN_HOST_PORT`, `BACKUP_CRON` | Not variables any more: the image path and tag, and the cron schedule, are service settings |

Changing a variable in Railway stages the change. Deploy it to apply: the API reads its settings at start.

### Client IP addresses

The API trusts the last `X-Forwarded-For` hop (`ServiceDefaultsExtensions.cs`). That address drives the anonymous
rate limits and the staff sign-in audit.

**[Verify]** on staging that the API's request logs and the admin's staff sign-in audit show your real public IP,
not a Railway address.
- If they show a Railway address, Railway's proxy adds more than one hop. Every anonymous caller then shares one
  rate-limit bucket.
- The fix is a small, separate change to the forwarded-headers settings.

---

## 3. Migrations: the pre-deploy command

`dotnet SecondChapter.Api.dll migrate` is the same command the old `migrate` container ran. It applies the EF Core
migrations and exits without starting the web server or Hangfire.

From Railway's docs:
- pre-deploy commands run "between building and deploying your application";
- they "execute within your private network and have access to your application's environment variables", so the
  command reaches `postgres.railway.internal` with the API's own connection string;
- "If your command fails, it will not be retried and the deployment will not proceed". The old version keeps
  serving, and the release workflow's smoke test fails because the version never changes.

Rules, unchanged from before:
- migrations only go forward;
- each migration must work with the version still running, because the old container serves traffic while the
  new one migrates and starts.

The admin has no migrations of its own; its staff tables come from the API's. That's why the workflows redeploy
`api` first and wait for its smoke test before redeploying `admin`.

---

## 4. How a version reaches each environment

Images are built and tested once in CI, then the same image moves between environments:

| Step | Who | What |
| --- | --- | --- |
| Push to `main` | `ci.yml` | Tests everything. Builds `api`, `admin` and `backup` and pushes them to GHCR as `sha-<commit>` and `staging`. Then `infra/scripts/railway-deploy.sh api` starts a fresh deployment and waits for it, `smoke.sh` waits for `/v1/status` to show `sha-<commit>`, then the script deploys `admin` and `backup` (skipping one never deployed). |
| Release | `release.yml`, target `production` | A second person approves (GitHub environment `production`, required reviewers). The workflow checks that CI passed for that commit, moves the `production` tag to `sha-<commit>`, and deploys `api` with `infra/scripts/railway-deploy.sh`. It smoke-tests until `/v1/status` shows that version, then deploys `admin` and `backup` the same way. |
| Rollback | `release.yml` again | Run it with the previous good `sha-…`. Migrations stay forward. |

Why a moving tag and `railway redeploy`:
- Railway's private-registry guide describes exactly this: push a mutable tag such as `:production`, then
  `railway redeploy --service <name> --yes`, which pulls the tag again.
- The CLI has no documented command to set a new image tag on a service. The docs read on 2026-12-09 list only
  `--service`, `--yes` and `--json` for `redeploy`.
- So the immutable `sha-…` tags give history and rollback, and the moving tag says what each environment runs.

The CLI authenticates with `RAILWAY_TOKEN`, a **project token**. A project token "is scoped to one environment", so
the staging token can't touch production. Create one token per environment in the project's settings.

**[Verify]** whether redeploying the `backup` cron service runs a backup right away or only updates the image for
the next scheduled run. Either is fine.

---

## 5. Backups and restore

Full procedure: `docs/ops/backup-restore.md`. Summary:
- Every night the `backup` service runs `pg_dump`, encrypts with `age` to the owner's **public** key, and uploads
  the file and its manifest with `rclone`. The upload goes to a bucket at **another provider**, never Railway, so
  losing the Railway account doesn't lose the backups.
- The `age` private key never goes to Railway, GitHub or any server. It lives offline with the owner and a deputy.
- **Monthly drill:** `infra/scripts/railway-restore.sh drill` on the owner's machine. It downloads the newest
  offsite backup, restores it into a throwaway local Postgres, checks it, and logs PASS or FAIL in
  `docs/ops/restore-drills.md`. The drill needs no access to Railway.
- **Real restore:** `infra/scripts/railway-restore.sh restore`. It restores into a **new** database on the
  environment's Postgres, through a TCP proxy that is turned on for the duration and off again. The operator then
  points the API and admin at the new database. Steps are in `backup-restore.md`.

---

## 6. Admin access (owner decision)

**Decided 2026-12-02 for Coolify:** the admin was never on the public internet; staff reached it over Tailscale.
That decision needs re-making for Railway. CLAUDE.md allows the admin "on its own subdomain behind the admin
login", with an IP allowlist, Tailscale or Cloudflare Access as extra layers.

| Option | What it takes | Notes |
| --- | --- | --- |
| A. Public domain `admin.<domain>` behind sign-in | Generate a domain on `admin` | Sign-in is email, password and a mandatory authenticator code, with lockout and short sessions. Simplest; the admin login page is reachable by anyone. |
| A+. Option A plus Cloudflare Access in front | DNS through Cloudflare, an Access policy for staff emails | Adds a second sign-in before the page loads. Free tier user limits: **[Verify]**. |
| B. No public domain; Tailscale into the private network | A Tailscale subnet-router service in the environment | Keeps the 2026-12-02 rule. **[Verify]** Railway's support for this (a Railway guide exists for a Tailscale subnet router; I haven't read it). |

**Until you decide, give the admin no public domain.** Staging has no reachable admin until then; that's
deliberate.

---

## 7. One-time setup

Do staging first, completely, then production the same way with **new** values for every secret.

1. **Plan and registry access (owner decision).** Railway pulls **private** registry images only on the **Pro**
   plan: "Private registry credentials are available on the Pro plan. Public images work on any plan" (Railway
   docs). The account is on **Hobby** today. Choose one:
   - upgrade to Pro (recommended); or
   - make the three GHCR packages public. Our images hold compiled code and no secrets, but anyone could download
     and inspect them; or
   - have Railway build from the GitHub repo instead of GHCR. Then CI no longer decides which image is deployed;
     this needs workflow changes and isn't what this page describes.
2. **Project.** Create the project `second-chapter`. Rename the default environment to `production` and create
   `staging`. Set the region of every service to **Southeast Asia (Singapore)**.
3. **Services.** In each environment, create the services from section 2 with exactly those names. For the image
   services:
   - choose Source → Docker Image and enter the full path;
   - under Settings → Source → Registry Credentials, paste a GitHub personal access token with **only**
     `read:packages`. Railway's guide: "The `write:packages` token from your CI pipeline should not be reused here."
4. **Bucket.** Create the `documents` bucket in each environment: on the canvas, **Create** → **Bucket**, name
   `documents`, region **Singapore**. The region can never change afterwards. Connect it to the api service
   ("Connecting a bucket to the api service", section 2). Then apply the lifecycle rule, with any S3 tool and the
   bucket's own keys:

   ```bash
   cat > lifecycle.json <<'JSON'
   {"Rules":[{"ID":"verification-backstop-45d","Status":"Enabled","Filter":{"Prefix":"verification/"},"Expiration":{"Days":45}}]}
   JSON
   docker run --rm -e AWS_ACCESS_KEY_ID -e AWS_SECRET_ACCESS_KEY -e AWS_DEFAULT_REGION=auto -v "$PWD/lifecycle.json:/l.json:ro" \
     amazon/aws-cli --endpoint-url https://t3.storageapi.dev s3api put-bucket-lifecycle-configuration \
     --bucket <bucket name> --lifecycle-configuration file:///l.json
   ```

   Read it back with `s3api get-bucket-lifecycle-configuration --bucket <bucket name>`.
5. **Variables.** Fill each service from `infra/railway/*.env.example`.
   - Generate every secret with `openssl rand -base64 32`, unless the file says otherwise.
   - Staging and production must not share a single secret.
6. **Domains.** Add `api-staging.<domain>` and `api.<domain>` as custom domains on the two `api` services, and set
   the DNS records Railway shows. Railway issues the TLS certificate. (TLS everywhere: CLAUDE.md.)
7. **Railway project token** (one per environment). The workflows use it to run `railway redeploy`. A project token
   is scoped to one environment, so the staging token can't touch production.
   1. Railway dashboard → project `second-chapter` → **Settings** (top right of the project canvas) → **Tokens**.
   2. Under project tokens, enter a name such as `github-actions-staging`, choose the environment **staging**, and
      create it.
   3. Copy the token. Railway shows it **once**. Don't paste it anywhere except step 8.
   4. For production later: the same steps, with the name `github-actions-production` and the environment
      **production**.
8. **GitHub environment `staging`.**
   1. GitHub → repository `websabre/secondchapter` → **Settings** → **Environments**.
   2. Click `staging` if it's listed (the first CI run may have created it). Otherwise **New environment**, name
      `staging`, **Configure environment**.
   3. Under **Environment secrets** → **Add environment secret**: name `RAILWAY_TOKEN`, value the staging token from
      step 7 → **Add secret**.
   4. Under **Environment variables** → **Add environment variable**: name `STAGING_API_URL`, value
      `https://api-staging-d003a2d8.up.railway.app` (later `https://api-staging.<domain>`) → **Add variable**.
   5. Leave `STAGING_ADMIN_URL` unset while the admin has no public domain (section 6).
   6. Check: **Actions** → the latest `ci` run → **Re-run failed jobs**. `Deploy to staging (Railway) and smoke
      test` should pass "Check the settings", redeploy api, and end with "All smoke checks passed".
   7. If it fails with "Unauthorized" or "Project not found", the token is for another environment or was copied
      incompletely. Create a new one and replace the secret.

   **GitHub environment `production`** (before the first release): the same steps with the production token,
   variable `PRODUCTION_API_URL`, and under **Deployment protection rules** tick **Required reviewers** and add
   the second person, so each release waits for their approval. Delete the old `COOLIFY_*` secrets if they were
   ever created.
9. **First deploy.** Push to `main` and watch `deploy-staging`. Its log shows the migration in the pre-deploy step
   on Railway, and the smoke test ending with "API is running version sha-…".
10. **Backups.** Run the `backup` service once by hand (Railway: Run now, or `railway cron run`; **[Verify]** the
    exact CLI syntax). Check that the file appears in the offsite bucket. Then run the first drill
    (`docs/ops/backup-restore.md`).

---

## 8. Before production: what the Singapore decision still needs

These are tracked in `docs/open-questions.md` and `docs/go-live.md`:

1. **Public copy says the data stays in India.** That's false once production runs in Singapore:
   - the promo site's hero fact "Your data stays in India" (`apps/web/src/i18n/strings.ts`, `hero.fact.india`);
   - the `/privacy` page ("On servers in India", and "Your data is kept on servers in India").

   Counsel words the replacement (where the data is, and the Sentry EU exception), and then the site changes.
   **Blocks production; staging holds test data only.** This change didn't edit the copy, because the user asked
   for no change in app behaviour, and the wording is a legal statement.
2. **Counsel on the transfer:** DPDP (cross-border transfer of personal data, including verification documents) for
   data stored in Singapore. Brief counsel before any real member signs up.
3. **Railway plan:** see setup step 1.
4. **Admin access:** section 6.
5. **Offsite backup provider:** Cloudflare R2, decided 2026-12-10 (`docs/open-questions.md`). Section 8 has the
   setup steps.
6. **Railway's data processing terms** for the account: sub-processors, breach notice, and deletion when the
   account closes. For counsel.
