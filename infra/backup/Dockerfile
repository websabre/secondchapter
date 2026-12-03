# Nightly encrypted Postgres backups (M8). pg_dump (custom format) -> age (public-key encryption) -> local
# volume and an offsite S3-compatible bucket via rclone. The server holds only the age *public* key; the
# private key lives offline with the owner and is needed only to restore.
# Licences: PostgreSQL (PostgreSQL licence), age (BSD-3-Clause), rclone (MIT).
FROM postgres:17-alpine
RUN apk add --no-cache age rclone bash coreutils
COPY backup.sh restore.sh entrypoint.sh /usr/local/bin/
RUN chmod +x /usr/local/bin/*.sh
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
