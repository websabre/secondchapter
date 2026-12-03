# M8 — Hardening: status report

Spec: [M8.md](M8.md). Covers FR-70, the non-functional requirements and DPDP. Checkpoint: the restore drill
succeeds from a backup; deletion is proven end to end; the security checklist is signed off with open items
listed for counsel.

## Checkpoint evidence

| Check | Evidence |
| --- | --- |
| The restore drill succeeds | `infra/scripts/restore-drill.sh`:<br>1. builds the backup image;<br>2. takes an `age`-encrypted `pg_dump` of the compose database;<br>3. checks that the file is not plain text;<br>4. restores it into a throwaway Postgres;<br>5. verifies the checksum, `pg_restore`, the last migration, and every table (none that had rows comes back empty).<br>Two PASS runs are in `docs/ops/restore-drills.md`. The second covered 2,000 members, about 7,000 messages and about 640 requests. |
| Deletion is proven end to end | `DeletionEndToEndTests`. The member has verification documents in S3, photos, consents, filters, a like, a match, chat both ways, notifications, reports both ways, a ticket, a payment, a pass, a block and an export. After one tap:<br>• the account is signed out at once;<br>• the job runs;<br>• **every uuid, text, array and jsonb column of every table** is scanned for the id and the phone;<br>• every stored object returns 404;<br>• Valkey keys are scanned.<br>Only the audit `member.deleted` record remains. **The scan found a real leak, now fixed:** other members' notifications kept the deleted member as the actor. |
| The security checklist is signed off, with open items for counsel | `docs/security/checklist.md`: every CLAUDE.md rule with its evidence. Signed by the lead engineer. Owner and counsel rows are blank. Six items are listed for counsel. |

## Also done

- **Pause:**
  - hides the member from everyone's suggestions;
  - stops their likes (`account_paused`) and their own suggestions;
  - matches and chat keep working;
  - resuming counts as activity;
  - audited.
- **Consents:**
  - `GET /v1/me/consents` lists each consent with its exact wording;
  - withdrawing verification consent erases the documents (checked against storage) and the case;
  - account consent is withdrawn by deleting the account.
- **Data export (stub):** `GET /v1/me/export` returns the member's own data only (a test checks that no other
  member's name or id appears). It is `no-store`, limited to 3 a day, and message text and photo files are
  listed by count.
- **Retention:** a daily `data-retention` job deletes old notifications, daily suggestions, expired passes,
  closed requests, ended refresh tokens, processed webhooks, unpaid payment attempts, closed tickets and
  resolved reports. It audits counts only. The periods are proposals for counsel.
- **Rate limits everywhere:**
  - a global sliding window per member (300 a minute) and per anonymous IP (600 a minute, generous for
    carrier NAT); health checks, the internal port and the signed webhook are exempt;
  - per-action limits on chat sends, likes, reports, support, uploads, checkout and export;
  - all configurable under `RateLimits:*`.
- **Load test:** see `docs/ops/load-test.md`.
  - The first run failed: about 0.4% of requests got errors, from Postgres running out of connections.
  - Fixed by bounding the connection pools.
  - Then 200 members: read p95 14 ms. 400 members, cold cache: read p95 15 ms. 0 failures in both.
- **Backups:**
  - a `backup` service in the deploy compose (nightly; `age` public key; local volume plus an offsite bucket
    through `rclone`);
  - the image is built in CI;
  - `docs/ops/backup-restore.md` covers setup, the monthly drill, a real restore, and re-running deletions
    after a restore.
- **Accessibility pass:**
  - 36 widget checks: 12 key screens in English and Telugu at 200% text on a 360 × 640 phone, plus the
    Android tap-target, label and contrast guidelines;
  - fixed: the chat safety tip squeezed the conversation at 200% (it now scrolls with it), and the support
    topic overflowed.
- **Release checklist, automated:** `infra/scripts/release-check.sh` runs:
  - all test suites;
  - the OpenAPI contract check;
  - migrations on a clean database and from the previous release;
  - the vulnerable-package check;
  - the secrets grep;
  - the restore-drill age check;
  - `npm audit`;
  - the smoke test.
  It then prints the manual on-device checks. Run on 2026-12-03, every automated step passed.
- **Privacy screen in the app:**
  - pause switch;
  - consents with their wording and a confirmed withdrawal;
  - a copy of the member's data.
- **Breach-response runbook:** `docs/security/breach-response.md`.

## Tests

API: 168 unit and 119 API tests. Admin: 33. Mobile: 86 widget tests, including 36 accessibility checks.
Web: 13. All pass.

## Demo script

1. `infra/scripts/release-check.sh`: every automated step passes, and the manual checks are listed at the
   end.
2. `infra/scripts/restore-drill.sh`: PASS, and a new line in `docs/ops/restore-drills.md`.
3. Run the load test (see `docs/ops/load-test.md` for the seed and run commands). It prints a table and
   `RESULT: PASS`.
4. In the app, under **Me**, open **Privacy and your data**:
   - turn on **Pause**. A second member no longer gets you in **Today** (change their filters to refresh).
     Turn it off.
   - Withdraw verification. The badge goes and you're asked to verify again.
   - Tap **Get a copy of my data**.
5. Delete the account. Within the hour (the sweep runs at :15, or trigger `member-deletion-sweep` in
   Hangfire), `psql` shows no row with the id.
6. Read `docs/security/checklist.md` and sign the owner row.

## Not done

- **WAL archiving and point-in-time restore.** The recovery point is up to 24 hours until the offsite
  bucket exists and WAL-G is added (open question).
- **Play Integrity attestation.** Production fails closed until it's implemented. This needs the Play
  Console app (M9 store setup).
- **Full data export** (message text, photo files, a download link). This is a stub, pending counsel.
- **The load test on the real VPS.** It ran on a laptop; repeat on staging in M9.
- **A manual TalkBack pass on a device.** The widget guideline checks pass; the device pass is on the
  release checklist.
