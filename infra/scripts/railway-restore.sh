#!/usr/bin/env bash
# Restore a Railway environment's database from the offsite backup bucket (docs/ops/backup-restore.md).
# Runs on the owner's machine (needs Docker), never on Railway: the age PRIVATE key must not leave this machine.
#
#   infra/scripts/railway-restore.sh list               # the backups in the offsite bucket, newest last
#   infra/scripts/railway-restore.sh drill              # monthly drill: newest backup -> throwaway local Postgres,
#                                                       #   verified, logged in docs/ops/restore-drills.md
#   infra/scripts/railway-restore.sh restore            # real restore into a NEW database on the target server
#
# Env:
#   OFFSITE_ENV_FILE          file with RCLONE_REMOTE and RCLONE_CONFIG_OFFSITE_* (the same names as the backup
#                             service; keep it outside Git). Default: ~/.config/second-chapter/offsite-$ENVIRONMENT.env
#   ENVIRONMENT               production (default) or staging; used for the default file and the drill log
#   BACKUP_AGE_IDENTITY_FILE  the age private key file (required for drill and restore)
#   BACKUP_NAME               a specific backup, e.g. sc-20261209T203000Z (default: the newest)
#   restore only:
#     TARGET_PGHOST TARGET_PGPORT TARGET_PGUSER TARGET_PGPASSWORD
#                             the environment's Postgres through a TCP proxy you turn on for the restore and off after
#     RESTORE_DB              new database name (default secondchapter_restored_<UTC date>); never the live database
set -euo pipefail
mode="${1:-}"
case "$mode" in list|drill|restore) ;; *) sed -n '2,20p' "$0"; exit 2 ;; esac

root=$(cd "$(dirname "$0")/../.." && pwd)
env_name="${ENVIRONMENT:-production}"
offsite="${OFFSITE_ENV_FILE:-$HOME/.config/second-chapter/offsite-$env_name.env}"
[[ -f "$offsite" ]] || { echo "No offsite settings at $offsite (set OFFSITE_ENV_FILE)"; exit 1; }
remote=$(grep -E '^RCLONE_REMOTE=' "$offsite" | head -1 | cut -d= -f2- | sed 's/[[:space:]]*#.*$//')
[[ -n "$remote" ]] || { echo "RCLONE_REMOTE is empty in $offsite"; exit 1; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
chmod 700 "$work"

docker build -q -t second-chapter-backup "$root/infra/backup" >/dev/null
rclone_run() { docker run --rm --env-file "$offsite" -v "$work:/work" second-chapter-backup rclone "$@"; }

backups=$(rclone_run lsf "$remote/" --include 'sc-*.dump.age' | sort)
[[ -n "$backups" ]] || { echo "No backups in $remote"; exit 1; }
if [[ "$mode" == list ]]; then echo "$backups"; exit 0; fi

name="${BACKUP_NAME:-$(echo "$backups" | tail -1 | sed 's/\.dump\.age$//')}"
echo "== fetch $name from $remote"
rclone_run copy "$remote/$name.dump.age" /work/ --s3-no-check-bucket
rclone_run copy "$remote/$name.manifest.json" /work/ --s3-no-check-bucket || echo "   (no manifest; checksum and row checks will be skipped)"
: "${BACKUP_AGE_IDENTITY_FILE:?set BACKUP_AGE_IDENTITY_FILE (the offline age private key)}"

if [[ "$mode" == drill ]]; then
  DRILL_SOURCE="$env_name" DRILL_FROM_FILE="$work/$name.dump.age" BACKUP_AGE_IDENTITY_FILE="$BACKUP_AGE_IDENTITY_FILE" \
    "$root/infra/scripts/restore-drill.sh"
  exit $?
fi

# restore
: "${TARGET_PGHOST:?set TARGET_PGHOST}" "${TARGET_PGPORT:?set TARGET_PGPORT}" "${TARGET_PGUSER:?set TARGET_PGUSER}" "${TARGET_PGPASSWORD:?set TARGET_PGPASSWORD}"
db="${RESTORE_DB:-secondchapter_restored_$(date -u +%Y%m%d)}"
live=$(PGPASSWORD="$TARGET_PGPASSWORD" docker run --rm -e PGPASSWORD second-chapter-backup \
  psql -h "$TARGET_PGHOST" -p "$TARGET_PGPORT" -U "$TARGET_PGUSER" -d postgres -At \
  -c "SELECT datname FROM pg_database WHERE datname = '$db'" 2>/dev/null || true)
[[ -z "$live" ]] || { echo "Database $db already exists on the target; choose another RESTORE_DB"; exit 1; }
echo
echo "About to restore $name into a NEW database '$db' on $TARGET_PGHOST:$TARGET_PGPORT ($env_name)."
echo "The live database is not touched. Type the database name to go on:"
read -r answer
[[ "$answer" == "$db" ]] || { echo "Stopped."; exit 1; }
cp "$BACKUP_AGE_IDENTITY_FILE" "$work/identity.agekey"; chmod 600 "$work/identity.agekey"
docker run --rm -v "$work:/work" \
  -e PGHOST="$TARGET_PGHOST" -e PGPORT="$TARGET_PGPORT" -e PGUSER="$TARGET_PGUSER" -e PGPASSWORD="$TARGET_PGPASSWORD" \
  -e RESTORE_DB="$db" -e BACKUP_AGE_IDENTITY_FILE=/work/identity.agekey \
  second-chapter-backup restore "/work/$name.dump.age"
cat <<NEXT

Restored and verified into '$db'. Next (docs/ops/backup-restore.md, "Real restore"):
  1. Point ConnectionStrings__Postgres of api and admin at Database=$db, and redeploy api, then admin.
  2. Turn the Postgres TCP proxy OFF again.
  3. Re-run the deletions requested since $name (audit log: member.deletion.requested).
NEXT
