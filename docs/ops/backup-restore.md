# Backups and restore

## What runs

- **Nightly backup:** the `backup` service in the deploy compose runs `infra/backup/backup.sh` at 02:00 IST.
  1. `pg_dump` takes a custom-format dump.
  2. `age` encrypts it to the owner's **public** key. The server can't decrypt its own backups.
  3. The encrypted file and a manifest (size, SHA-256, last migration, approximate row counts, and no data)
     go to the `backups` volume and to a second India-region bucket through `rclone`.
  4. Backups older than 14 days are deleted in both places (`BACKUP_KEEP_DAYS`, TODO(counsel)).
- **Delete means deleted, backups included:** a deleted member stays in backups for at most
  `BACKUP_KEEP_DAYS`. That must appear in the privacy notice (open question). A restore must be followed
  by re-running deletions: see "After a restore".
- **Licences:** age (BSD-3), rclone (MIT), and the PostgreSQL client (PostgreSQL licence).

## One-time setup (owner)

1. On your own laptop, not the server, run `age-keygen -o second-chapter-backup.agekey`. Keep the file
   offline in two places (for example, a password manager and an encrypted USB drive). Put the public line
   (`age1...`) in `BACKUP_AGE_RECIPIENT`.
2. Create the second bucket in another India region or with another provider. Make it private, with
   versioning off. Create a key that can only write, list and delete in that bucket. Set `BACKUP_S3_*` and
   `BACKUP_RCLONE_REMOTE=offsite:<bucket>`.
3. Deploy. Then run a backup now and check the result:
   `docker compose exec backup /usr/local/bin/entrypoint.sh backup-now`.

## Monthly restore drill (required by the release check)

Restore a real offsite backup on a machine that is **not** production:

```bash
rclone copy offsite:<bucket>/sc-<latest>.dump.age ./drill/ && rclone copy offsite:<bucket>/sc-<latest>.manifest.json ./drill/
DRILL_SOURCE=production DRILL_FROM_FILE=./drill/sc-<latest>.dump.age BACKUP_AGE_IDENTITY_FILE=~/second-chapter-backup.agekey \
  infra/scripts/restore-drill.sh
```

The drill restores into a throwaway Postgres container, then checks:

- the checksum;
- that `pg_restore` completes with no errors;
- the last migration;
- that every table exists;
- that no table that had rows comes back empty.

It appends PASS or FAIL to `docs/ops/restore-drills.md`. Commit that file. `release-check.sh` fails when
the last PASS is more than 35 days old.

Locally, `infra/scripts/restore-drill.sh` with no arguments backs up the compose database with a temporary
key and restores it.

## Real restore (production outage)

1. Stop the API and admin, leaving Postgres running:
   `docker compose stop api admin`.
2. Restore into a new database:

   ```bash
   RESTORE_DB=secondchapter_restored BACKUP_AGE_IDENTITY_FILE=... \
     docker compose run --rm -v ./drill:/work backup restore /work/sc-....dump.age
   ```

3. Check the result. Then point `POSTGRES_DB` at the new database (or rename the databases), and start the
   API and admin.
4. **After a restore:** re-run deletions requested since the backup. Every `member.deletion.requested` in the
   audit log after the backup time must be deleted again: delete the account through the admin, or run the
   `member-deletion-sweep` job once their status is `pending_deletion`. Also re-apply verification-document
   deletions, which happen automatically on the next hourly sweep.

## Not done yet

- **WAL archiving for point-in-time restore** (spec NFR). This needs the offsite bucket and a WAL-G sidecar
  (Apache-2.0). Until then the recovery point is up to 24 hours. Open question: accept that for the pilot,
  or add WAL-G before launch.
