#!/usr/bin/env bash
# One encrypted backup. Env:
#   PGHOST PGPORT PGDATABASE PGUSER PGPASSWORD   source database
#   BACKUP_AGE_RECIPIENT    age public key (age1...) - required; backups are never written unencrypted
#   BACKUP_DIR              local directory (default /backups)
#   BACKUP_KEEP_DAYS        local and remote retention (default 14)
#   RCLONE_REMOTE           optional, e.g. "offsite:secondchapter-backups" (configure via RCLONE_CONFIG_OFFSITE_* env)
# Output: sc-<UTC timestamp>.dump.age plus .manifest.json (sizes, sha256, table row counts; no data).
set -euo pipefail
: "${BACKUP_AGE_RECIPIENT:?set BACKUP_AGE_RECIPIENT (age public key)}"
dir="${BACKUP_DIR:-/backups}"
keep="${BACKUP_KEEP_DAYS:-14}"
mkdir -p "$dir"
stamp=$(date -u +%Y%m%dT%H%M%SZ)
name="sc-$stamp"
tmp="$dir/.$name.partial"

# Plain row counts for the drill to compare against (numbers only).
counts=$(psql -At -v ON_ERROR_STOP=1 -c "
  SELECT coalesce(json_object_agg(schemaname || '.' || relname, n_live_tup ORDER BY 1), '{}')
  FROM pg_stat_user_tables WHERE schemaname NOT IN ('hangfire');")
migration=$(psql -At -c 'SELECT max(migration_id) FROM __ef_migrations_history' 2>/dev/null || echo "")

pg_dump --format=custom --no-owner --no-privileges | age -r "$BACKUP_AGE_RECIPIENT" -o "$tmp"
mv "$tmp" "$dir/$name.dump.age"
size=$(stat -c %s "$dir/$name.dump.age")
sha=$(sha256sum "$dir/$name.dump.age" | cut -d' ' -f1)
cat > "$dir/$name.manifest.json" <<JSON
{"name":"$name","createdAt":"$(date -u +%Y-%m-%dT%H:%M:%SZ)","bytes":$size,"sha256":"$sha","database":"$PGDATABASE","lastMigration":"$migration","approxRows":$counts}
JSON
echo "backup: wrote $name.dump.age ($size bytes)"

if [[ -n "${RCLONE_REMOTE:-}" ]]; then
  rclone copy "$dir/$name.dump.age" "$RCLONE_REMOTE/" --s3-no-check-bucket
  rclone copy "$dir/$name.manifest.json" "$RCLONE_REMOTE/" --s3-no-check-bucket
  rclone delete "$RCLONE_REMOTE/" --min-age "${keep}d" --include "sc-*" || echo "backup: remote prune failed (will retry tomorrow)"
  echo "backup: copied offsite to $RCLONE_REMOTE"
fi

find "$dir" -maxdepth 1 -name 'sc-*' -mtime "+$keep" -delete
echo "backup: done"
