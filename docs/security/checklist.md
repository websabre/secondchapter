# Security review checklist (M8)

One line for each rule in CLAUDE.md and the spec's non-functional requirements. **Status:**

- **Done:** shown by a test or a recorded run.
- **Infra:** set up in the deploy files; the owner confirms it on the server.
- **Open:** needs a decision, a provider or counsel. These are listed at the end.

## Transport, hosting and secrets

| Item | Status | Evidence |
| --- | --- | --- |
| TLS everywhere | Infra | The Coolify proxy terminates TLS for the API and site; the admin is reached over Tailscale. Cookies are `Secure` outside Development (`architecture.md`). |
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
| Rate limits everywhere | Done | A global limit per member and per IP. Per-action limits on chat, likes, reports, support, uploads, checkout and export. OTP and waitlist limits. `PrivacyTests`. |
| 18+ gate; under-18 sign-ups are blocked and only the block is recorded | Done | `AccountTests`. |

## Staff and admin

| Item | Status | Evidence |
| --- | --- | --- |
| Identity with email, password and a mandatory authenticator; no self-registration; seeded first admin; lockout; 20-minute sessions | Done | `StaffLoginTests`. |
| Roles: reviewer, support, admin, enforced in the console and again in the API | Done | Role tests on every admin page and endpoint. |
| Every admin sign-in and action is audited (append-only), with the staff IP | Done | A database trigger blocks UPDATE and DELETE. Audit assertions in each milestone's tests. |
| Staff IPs masked after the retention period | Done | `StaffIpRetentionJob` (365 days, TODO counsel). |
| Production admin network restriction (Tailscale or an allowlist) | Infra | `architecture.md`; owner to confirm on the production server. |

## Sensitive data

| Item | Status | Evidence |
| --- | --- | --- |
| Verification documents: encrypted, reviewer-only, every access logged, deleted after review | Done | M3 tests: storage 404 after deletion; only the reviewer who claimed the case can open it. |
| Withdrawing verification consent erases the documents | Done | `PrivacyTests`. |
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
| Data stays on India-region servers | Infra | One provider in Bangalore or Hyderabad (pending quotes). The backup bucket is in India. Sentry is EU, carries no personal data, and has PII scrubbed: **Open**, counsel to confirm. |

## Resilience

| Item | Status | Evidence |
| --- | --- | --- |
| Nightly encrypted backups, offsite | Done (local) / Infra | `infra/backup`. The drill log is in `docs/ops/restore-drills.md`. |
| Restore drill | Done | Two PASS runs on 2026-12-03, the second with 2,000 members. |
| Point-in-time restore (WAL archiving) | **Open** | See `docs/ops/backup-restore.md`. |
| Load at pilot scale | Done | `docs/ops/load-test.md`: twice pilot scale, read p95 15 ms, no failures. |
| Breach-response runbook | Done | `docs/security/breach-response.md` (legal timelines for counsel). |

## Open items for counsel

1. Retention periods: notifications 180 days; closed tickets 1 year; resolved reports 2 years; declined or
   expired requests 1 year; staff IPs 1 year; backups 14 days. Also what the privacy notice must say about
   backups.
2. Payment records after account deletion. Today they are deleted with the member; invoices may have to
   be kept for tax purposes.
3. Breach-notification timelines and formats (DPDP Rules, CERT-In), and the contacts.
4. Sending error events to Sentry's EU region with no personal data. Is that acceptable as a cross-border
   transfer, or should we self-host GlitchTip in India?
5. The consent wording for account, verification and waitlist, and whether separate consents are needed
   for analytics (M9) and payments.
6. Whether the data export must include message text and photo files, and the response time for export
   requests.

## Sign-off

| Role | Name | Date | Notes |
| --- | --- | --- | --- |
| Lead engineer | Claude (AI engineer on this repo) | 2026-12-03 | All "Done" items verified by the tests and runs cited. |
| Product owner | | | Confirms the "Infra" items on the servers. |
| Counsel | | | The open items above. |
