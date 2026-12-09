# Backups and restore

## What runs

- **Nightly backup:** the Railway cron service `backup` runs `infra/backup/backup.sh` at 02:00 IST (cron
  `30 20 * * *`, UTC) and exits (`docs/railway.md`). In the local compose stack the same image runs it with crond.
  1. `pg_dump` takes a custom-format dump.
  2. `age` encrypts it to the owner's **public** key. The server can't decrypt its own backups.
  3. The encrypted file and a manifest (size, SHA-256, last migration, approximate row counts, and no data)
     go to the offsite bucket through `rclone`. The bucket is at **a different provider from Railway**, so
     losing the Railway account or project doesn't lose the backups. (The copy in the container's `/backups`
     is thrown away when the cron run ends.)
  4. Backups older than 14 days are deleted in both places (`BACKUP_KEEP_DAYS`, TODO(counsel)).
- **Delete means deleted, backups included:** a deleted member stays in backups for at most
  `BACKUP_KEEP_DAYS`. That must appear in the privacy notice (open question). A restore must be followed
  by re-running deletions: see "After a restore".
- **Licences:** age (BSD-3), rclone (MIT), and the PostgreSQL client (PostgreSQL licence).

## One-time setup (owner)

1. On your own laptop, not a server, run `age-keygen -o second-chapter-backup.agekey`. Keep the file offline in two
   places (for example, a password manager and an encrypted USB drive), and give a named deputy access to one of
   them. Put the public line (`age1...`) in the backup service's `BACKUP_AGE_RECIPIENT`.
2. Create the offsite bucket at another provider, one per environment (owner decision, `docs/railway.md` section 8).
   Make it private, with versioning off. Create a key that can only write, list and delete in that bucket. Set
   `RCLONE_REMOTE=offsite:<bucket>` and `RCLONE_CONFIG_OFFSITE_*` on the backup service
   (`infra/railway/backup.env.example`).
3. On your laptop, keep the same settings for the drill in `~/.config/second-chapter/offsite-production.env` (and
   `offsite-staging.env`): `KEY=value` lines with no comments after the values, never in Git. The drill only
   reads, so a read-only key is better here if the provider offers one.
4. Run the backup service once by hand in Railway, then check that the file and its manifest are in the bucket:
   `infra/scripts/railway-restore.sh list`.

## Monthly restore drill (required by the release check)

On the **first Monday of each month**, the owner or deputy runs the drill on their own machine. It needs Docker,
the offline key and the offsite settings, and no access to Railway:

```bash
BACKUP_AGE_IDENTITY_FILE=~/keys/second-chapter-backup.agekey infra/scripts/railway-restore.sh drill
```

It fetches the newest backup from the offsite bucket and restores it into a throwaway Postgres on your machine,
then checks:

- the checksum;
- that `pg_restore` completes with no errors;
- the last migration;
- that every table exists;
- that no table that had rows comes back empty.

It appends PASS or FAIL to `docs/ops/restore-drills.md`. `release-check.sh` fails when the last PASS is more than
35 days old.

Locally, `infra/scripts/restore-drill.sh` with no arguments backs up the compose database with a temporary key and
restores it.

### Drill checklist

Copy this into the drill's PR or the ops channel, and tick each item:

- [ ] The newest backup in the offsite bucket is **less than 26 hours old**
      (`infra/scripts/railway-restore.sh list`). If not, the nightly run failed: check the backup service's
      cron runs in Railway before anything else.
- [ ] There is one backup for each of the last 14 nights (`BACKUP_KEEP_DAYS`), and nothing older.
- [ ] `railway-restore.sh drill` ends with `drill PASS`.
- [ ] The restore time in the log is noted, and is not much longer than last month's.
- [ ] The last migration in the drill output matches the one production runs (the newest migration in the
      release that's live).
- [ ] The backup file is encrypted (the drill checks this and fails on plain SQL).
- [ ] The age key still opens from **both** offline places. Once a quarter, the deputy runs the drill instead of
      the owner.
- [ ] The Postgres TCP proxy in Railway is **off** (it should only ever be on during a real restore).
- [ ] Commit `docs/ops/restore-drills.md` with the new line.
- [ ] If anything failed: alert the ops channel, fix it, and run the drill again the same week.

## Real restore (production outage)

1. Turn on `APP_MAINTENANCE=true` on the api service (members see the maintenance screen), then redeploy it.
2. In Railway, turn on the Postgres service's public TCP proxy **for the restore only**. Note its host and port.
3. Restore into a new database. The live database is not touched:

   ```bash
   ENVIRONMENT=production BACKUP_AGE_IDENTITY_FILE=~/keys/second-chapter-backup.agekey \
   TARGET_PGHOST=<proxy host> TARGET_PGPORT=<proxy port> TARGET_PGUSER=<PGUSER> TARGET_PGPASSWORD=<PGPASSWORD> \
     infra/scripts/railway-restore.sh restore
   ```

   It shows the backup it chose (the newest; set `BACKUP_NAME=sc-…` for another), asks you to type the new
   database name, restores, and verifies as the drill does.
4. Change `ConnectionStrings__Postgres` on **api** and **admin** to `Database=<the new name>`. Redeploy api (its
   pre-deploy migration brings the restored database up to the current schema), then admin.
5. **Turn the TCP proxy off.** Check in Railway that the Postgres service has no public networking.
6. **After a restore:** re-run deletions requested since the backup. Every `member.deletion.requested` in the
   audit log after the backup time must be deleted again: delete the account through the admin, or run the
   `member-deletion-sweep` job once their status is `pending_deletion`. Verification-document deletions are
   re-applied automatically on the next hourly sweep.
7. Set `APP_MAINTENANCE=false` and redeploy the api. Drop the old database only after a week without problems.

## Not done yet

- **WAL archiving for point-in-time restore** (spec NFR). This needs the offsite bucket and a WAL-G sidecar
  (Apache-2.0). Until then the recovery point is up to 24 hours. Open question: accept that for the pilot,
  or add WAL-G before launch.
- On Railway, Postgres is the PostgreSQL template, not our own container, so a WAL-G sidecar isn't a simple
  addition. Options: a custom Postgres image with WAL-G, or a Railway feature for volume backups or point-in-time
  restore (**[Verify]**: I haven't confirmed what Railway offers, or on which plan). A Railway-side backup would be
  an extra layer only; the offsite copy at another provider stays.
