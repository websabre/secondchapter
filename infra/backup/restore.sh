#!/usr/bin/env bash
# Restore one backup into a target database and verify it. Used by the monthly drill and in a real restore.
#   restore.sh <file.dump.age>      Env: BACKUP_AGE_IDENTITY_FILE (age private key file), PGHOST/PGPORT/PGUSER/PGPASSWORD
#                                   of the *target* server, RESTORE_DB (default secondchapter_restore).
# Verifies: sha256 matches the manifest; pg_restore completes with no errors; the last migration matches;
# every table in the manifest exists; key tables are not empty when they were not empty at backup time.
set -euo pipefail
file="${1:?usage: restore.sh <file.dump.age>}"
: "${BACKUP_AGE_IDENTITY_FILE:?set BACKUP_AGE_IDENTITY_FILE}"
db="${RESTORE_DB:-secondchapter_restore}"
manifest="${file%.dump.age}.manifest.json"

if [[ -f "$manifest" ]]; then
  want=$(sed -E 's/.*"sha256":"([0-9a-f]+)".*/\1/' "$manifest")
  got=$(sha256sum "$file" | cut -d' ' -f1)
  [[ "$want" == "$got" ]] || { echo "restore: FAIL checksum mismatch"; exit 1; }
  echo "restore: checksum ok"
fi

psql -d postgres -v ON_ERROR_STOP=1 -c "DROP DATABASE IF EXISTS \"$db\"" -c "CREATE DATABASE \"$db\""
age -d -i "$BACKUP_AGE_IDENTITY_FILE" "$file" | pg_restore --no-owner --no-privileges --exit-on-error -d "$db"
echo "restore: pg_restore ok into $db"

export PGDATABASE="$db"
if [[ -f "$manifest" ]]; then
  want_mig=$(sed -E 's/.*"lastMigration":"([^"]*)".*/\1/' "$manifest")
  got_mig=$(psql -At -c 'SELECT max(migration_id) FROM __ef_migrations_history')
  [[ "$want_mig" == "$got_mig" ]] || { echo "restore: FAIL migration $got_mig, expected $want_mig"; exit 1; }
  echo "restore: migrations ok ($got_mig)"
  tables=$(sed -E 's/.*"approxRows":\{(.*)\}\}.*/\1/' "$manifest" | tr ',' '\n')
  while IFS= read -r pair; do
    [[ -z "$pair" ]] && continue
    t=$(sed -E 's/^ *"([^"]+)".*/\1/' <<<"$pair"); n=$(sed -E 's/.*: *([0-9-]+).*/\1/' <<<"$pair")
    schema=${t%%.*}; rel=${t#*.}
    actual=$(psql -At -c "SELECT count(*) FROM \"$schema\".\"$rel\"") || { echo "restore: FAIL missing table $t"; exit 1; }
    if [[ "$n" -gt 0 && "$actual" -eq 0 ]]; then echo "restore: FAIL $t empty after restore (had ~$n)"; exit 1; fi
    printf 'restore:   %-40s backup~%-8s restored=%s\n' "$t" "$n" "$actual"
  done <<<"$tables"
fi
echo "restore: OK"
