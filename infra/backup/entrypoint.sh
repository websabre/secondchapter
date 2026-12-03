#!/usr/bin/env bash
# Runs the backup on a schedule (BACKUP_CRON, UTC; default 20:30 UTC = 02:00 IST), or once with "backup-now".
set -euo pipefail
case "${1:-schedule}" in
  backup-now) exec /usr/local/bin/backup.sh ;;
  restore) shift; exec /usr/local/bin/restore.sh "$@" ;;
  schedule)
    echo "${BACKUP_CRON:-30 20 * * *} /usr/local/bin/backup.sh >> /proc/1/fd/1 2>&1" > /etc/crontabs/root
    echo "backup: scheduled '${BACKUP_CRON:-30 20 * * *}' (UTC)"
    exec crond -f -l 8 ;;
  *) exec "$@" ;;
esac
