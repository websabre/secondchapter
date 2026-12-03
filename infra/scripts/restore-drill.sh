#!/usr/bin/env bash
# Backup and restore drill (M8; monthly in production). Takes a fresh encrypted backup of the stack's
# database, restores it into a separate, throwaway Postgres, verifies it, and appends the result to
# docs/ops/restore-drills.md. Exits non-zero if any step fails.
#   infra/scripts/restore-drill.sh                       # local compose stack (infra/.env)
#   DRILL_FROM_FILE=/path/sc-....dump.age BACKUP_AGE_IDENTITY_FILE=~/keys/backup.agekey infra/scripts/restore-drill.sh
#       # production drill: restore a real offsite backup with the offline key (run on a separate machine)
set -euo pipefail
root=$(cd "$(dirname "$0")/../.." && pwd)
env_file="${ENV_FILE:-$root/infra/.env}"
work=$(mktemp -d)
trap 'docker rm -f sc-drill-pg >/dev/null 2>&1 || true; rm -rf "$work"' EXIT
set -a; [[ -f "$env_file" ]] && source "$env_file"; set +a
network="${DRILL_NETWORK:-second-chapter_default}"

echo "== build backup image"
docker build -q -t second-chapter-backup "$root/infra/backup" >/dev/null

if [[ -z "${DRILL_FROM_FILE:-}" ]]; then
  echo "== drill key pair (local only; production uses the owner's offline key)"
  docker run --rm --entrypoint age-keygen second-chapter-backup > "$work/drill.agekey" 2>/dev/null
  recipient=$(grep -o 'age1[0-9a-z]*' "$work/drill.agekey")
  echo "== backup the live database"
  docker run --rm --network "$network" -v "$work:/backups" \
    -e PGHOST=postgres -e PGPORT=5432 -e PGDATABASE="$POSTGRES_DB" -e PGUSER="$POSTGRES_USER" -e PGPASSWORD="$POSTGRES_PASSWORD" \
    -e BACKUP_AGE_RECIPIENT="$recipient" second-chapter-backup backup-now
  file=$(ls "$work"/sc-*.dump.age | head -1)
  identity="$work/drill.agekey"
else
  cp "$DRILL_FROM_FILE" "$work/"; [[ -f "${DRILL_FROM_FILE%.dump.age}.manifest.json" ]] && cp "${DRILL_FROM_FILE%.dump.age}.manifest.json" "$work/"
  file="$work/$(basename "$DRILL_FROM_FILE")"
  cp "${BACKUP_AGE_IDENTITY_FILE:?set BACKUP_AGE_IDENTITY_FILE}" "$work/drill.agekey"; identity="$work/drill.agekey"
fi
# The encrypted file must not contain plain SQL or data.
if head -c 4096 "$file" | grep -aq "PGDMP\|CREATE TABLE"; then echo "FAIL: backup is not encrypted"; exit 1; fi
echo "== backup is encrypted ($(stat -f %z "$file" 2>/dev/null || stat -c %s "$file") bytes)"

echo "== throwaway Postgres for the restore"
docker run -d --name sc-drill-pg -e POSTGRES_PASSWORD=drill postgres:17-alpine >/dev/null
for _ in $(seq 1 30); do docker exec sc-drill-pg pg_isready -U postgres >/dev/null 2>&1 && break; sleep 1; done
sleep 2
drill_ip=$(docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' sc-drill-pg)

start=$(date +%s)
set +e
out=$(docker run --rm -v "$work:/work" -e PGHOST="$drill_ip" -e PGUSER=postgres -e PGPASSWORD=drill \
  -e BACKUP_AGE_IDENTITY_FILE=/work/drill.agekey second-chapter-backup restore "/work/$(basename "$file")" 2>&1)
status=$?
set -e
echo "$out"
secs=$(( $(date +%s) - start ))
result=$([[ $status -eq 0 ]] && echo PASS || echo FAIL)
log="$root/docs/ops/restore-drills.md"
mkdir -p "$(dirname "$log")"
[[ -f "$log" ]] || printf '# Restore drills\n\nAppended by infra/scripts/restore-drill.sh. Production needs one PASS a month (release check).\n\n| Date (UTC) | Source | Backup | Result | Restore time |\n| --- | --- | --- | --- | --- |\n' > "$log"
printf '| %s | %s | %s | %s | %ss |\n' "$(date -u +%Y-%m-%dT%H:%MZ)" "${DRILL_SOURCE:-local}" "$(basename "$file")" "$result" "$secs" >> "$log"
echo "== drill $result in ${secs}s (logged in docs/ops/restore-drills.md)"
[[ $status -eq 0 ]]
