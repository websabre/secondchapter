# Security review checklist (M8)

One line for each rule in CLAUDE.md and the spec's non-functional requirements. **Status:**

- **Done:** shown by a test or a recorded run.
- **Infra:** set up in the deploy files; the owner confirms it on the server.
- **Open:** needs a decision, a provider or counsel. These are listed at the end.

## Transport, hosting and secrets

| Item | Status | Evidence |
| --- | --- | --- |
| TLS everywhere | Infra | Railway terminates TLS for the API (and the admin, if it gets a domain); Cloudflare for the site. Private-network traffic between services is inside Railway's WireGuard network. Cookies are `Secure` outside Development (`architecture.md`). |
| No public database or Valkey port | Infra | The deploy compose exposes only `8080` for the API; Postgres and Valkey are on the network only. |
| Admin endpoints never public | Done | `InternalOnlyFilter` checks the socket's port plus a shared key. The smoke test checks for 404 on the public URL. |
| SSH keys only | Infra | `deploy.md`: one-time server setup (owner to confirm). |
| Secrets out of Git | Done | `.env.example` files hold empty values. The release check greps for live keys and private keys. |
| Production refuses test doubles | Done | The fake OTP sender, the fake identity provider and the fake payment gateway are refused when `ASPNETCORE_ENVIRONMENT=Production`. |
| Dependencies without known vulnerabilities | Done | The release check runs `dotnet list package --vulnerable` and `npm audit`. |

## Members, OTP and sessions

| Item | Status | Evidence |
| --- | --- | --- |
| OTP stored only as a hash; 5-minute expiry; 5 attempts, then a lock | Done | Auth API tests. |
| OTP limits by phone, device and IP; a daily cap against SMS pumping; app attestation before sending | Done for limits and cap; **Open** for attestation | Auth tests. Production attestation (Play Integrity) fails closed until it is implemented. |
| No passwords for members; refresh tokens rotate and can be revoked; reuse is detected | Done | Auth tests. |
| Rate limits everywhere | Done | A global limit per member and per IP. Per-action limits on chat, likes, reports, support, uploads, checkout, export and the filter count preview (60 per 10 minutes). OTP and waitlist limits. `PrivacyTests`. |
| 18+ gate; under-18 sign-ups are blocked and only the block is recorded | Done | `AccountTests`. |

## Staff and admin

| Item | Status | Evidence |
| --- | --- | --- |
| Identity with email, password and a mandatory authenticator; no self-registration; seeded first admin; lockout; 20-minute sessions | Done | `StaffLoginTests`. |
| Admins manage staff: one-time password replaced after the code step, roles, remove access (sessions end within 5 minutes), authenticator and password resets, never on your own account; all audited | Done | `StaffManagementTests`. |
| Roles: reviewer, support, admin, enforced in the console and again in the API | Done | Role tests on every admin page and endpoint. |
| Every admin sign-in and action is audited (append-only), with the staff IP | Done | A database trigger blocks UPDATE and DELETE. Audit assertions in each milestone's tests. |
| Staff IPs masked after the retention period | Done | `StaffIpRetentionJob` (365 days, TODO counsel). |
| Production admin access layer | Infra | `docs/railway.md` section 6: owner decision (sign-in only, plus Cloudflare Access, or Tailscale). |

## Sensitive data

| Item | Status | Evidence |
| --- | --- | --- |
| Verification documents: encrypted, reviewer-only, every access logged, deleted after review | Done | M3 tests: storage 404 after deletion; only the reviewer who claimed the case can open it. |
| Withdrawing verification consent erases the documents | Done | `PrivacyTests`. |
| No copy of a picked document or photo stays on the phone | Done (2026-12-06) | The app deletes the pickers' cache copies as soon as it has read the file, and again on start, sign-out and account deletion. `test/picker_cache_test.dart`; checked on the emulator. |
| Chat bodies encrypted at rest | Done | M6 tests. |
| No phone numbers, document content, chat text or tokens in logs, Sentry or analytics | Done | Sentry scrubber tests and log-capture assertions (M0, M3, M6). The M9 analytics carry no content. |
| Photos: EXIF and GPS stripped; FLAG_SECURE on photo and verification screens | Done | M4 tests; the app's `SecureScreen`. |
| Caste and immigration status not stored; community optional | Done | Schema review: `community` is a nullable, optional filter only. |

## Privacy rights (FR-70, DPDP)

| Item | Status | Evidence |
| --- | --- | --- |
| One-tap account deletion, finished within 24 hours | Done | `DeletionEndToEndTests`: after deletion, every table, the object store and Valkey are scanned; only the audit `member.deleted` record remains. An hourly sweep is the backstop. |
| One-tap photo deletion | Done | M4: the photo and its blurred copy are deleted from storage at once. |
| Pause | Done | `PrivacyTests`. |
| Consent records with the exact wording; withdrawal | Done | `PrivacyTests`. |
| Data export | Done (stub) | `/v1/me/export`, limited to 3 a day; holds the member's own data only. |
| Retention periods | Done; **Open** for the periods themselves | `DataRetentionJob` with proposed periods (counsel). |
| Data location stated truthfully | Infra | Since 2026-12-09: Railway, Singapore (owner decision). Backups at another provider (location as chosen). Sentry is EU, carries no personal data, and has PII scrubbed. **Open:** counsel on DPDP, and the public copy that still says "India" (go-live B6). |

## Resilience

| Item | Status | Evidence |
| --- | --- | --- |
| Nightly encrypted backups, offsite | Done (local) / Infra | `infra/backup`. The drill log is in `docs/ops/restore-drills.md`. |
| Restore drill | Done | Two PASS runs on 2026-12-03, the second with 2,000 members. |
| Point-in-time restore (WAL archiving) | **Open** | See `docs/ops/backup-restore.md`. |
| Load at pilot scale | Done | `docs/ops/load-test.md`: twice pilot scale, read p95 15 ms, no failures. |
| Breach-response runbook | Done | `docs/security/breach-response.md` (legal timelines for counsel). |

## Items for counsel

Owner's starting proposals of 2026-12-05 are built. Counsel confirms or changes them.

1. **Retention (built as proposed).** Verification documents are deleted when the reviewer decides (approve or
   reject); only the outcome and the audit record stay. Backups 14 days (the proposal allows 14 to 30). Staff
   IPs 365 days. Support tickets 12 months. Also: notifications 180 days, resolved reports 2 years, declined or
   expired requests 1 year. Counsel: confirm, and the privacy-notice wording about backups.
2. **Payment records after deletion (built as proposed).** Paid records are kept for accounting, detached from the
   member (no member id, no name, no phone), then deleted after `RETENTION_ACCOUNTING_RECORDS_YEARS` (8, a
   placeholder). The privacy page says so. TODO(CA): the required period.
3. **Breach timelines and formats** (DPDP Rules, CERT-In) and the contacts: counsel decides.
4. **Sentry EU is treated as data leaving India.** Events carry no personal data (scrubbed in the app), and the
   privacy page lists it as processing outside India. Counsel decides whether that is acceptable or whether to
   self-host GlitchTip in India.
5. **Consent wording and separate consents** (analytics, payments): counsel decides.
6. **Export scope (built as proposed).** The member's own profile, Chapter Card, matches (by reference), their own
   messages, requests and payments. Other members' data and internal moderation notes are left out. Photo files
   are not in the JSON (on request through support). Counsel: the response time.

## Sign-off

| Role | Name | Date | Notes |
| --- | --- | --- | --- |
| Lead engineer | Claude (AI engineer on this repo) | 2026-12-03 | All "Done" items verified by the tests and runs cited. |
| Product owner | | | Confirms the "Infra" items on the servers. |
| Counsel | | | The open items above. |
