#!/usr/bin/env bash
# =============================================================================
# verify-backup.sh - prove that a backup can really be restored (NON-DESTRUCTIVE)
#
# Restores a backup into a TEMPORARY database (ZaynaDB_verify), runs DBCC CHECKDB on it, compares row counts with the live
# database, then drops the temporary database. The live database is never touched and the app keeps running.
# A backup that has never been restored is only a hope: run this after backups you care about and at least weekly (cron).
#
# Usage:  deploy/scripts/verify-backup.sh [backups/zaynadb_YYYYmmdd_HHMMSS.bak.gz]     (default: the newest backup)
# Exit code 0 = restored and consistent; anything else = do NOT trust this backup.
# =============================================================================
set -euo pipefail
cd "$(dirname "$0")/../.."

[ -f .env ] || { echo "ERROR: .env not found in $(pwd)" >&2; exit 1; }
COMPOSE=(docker compose --env-file .env -f docker-compose.prod.yml)
TEMP_DB="ZaynaDB_verify"
REMOTE_BAK="/var/opt/mssql/backup/verify-backup.bak"

FILE="${1:-}"
if [ -z "$FILE" ]; then
  FILE="$(ls -1t backups/zaynadb_*.bak.gz 2>/dev/null | head -n 1 || true)"
fi
if [ -z "$FILE" ] || [ ! -f "$FILE" ]; then
  echo "ERROR: no backup file found. Create one first with deploy/scripts/backup.sh" >&2
  exit 1
fi

# Runs the SQL given on stdin inside the database container as sa (the password is read there, never on the host).
sqlin() {
  # shellcheck disable=SC2016
  "${COMPOSE[@]}" exec -T db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -h -1 -W -s "|" -i /dev/stdin'
}

TMP="$(mktemp -d)"
cleanup() {
  set +e
  # Whatever happened, never leave the temporary database or the copied backup behind.
  printf "IF DB_ID(N'%s') IS NOT NULL BEGIN ALTER DATABASE [%s] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [%s]; END\nGO\n" \
    "$TEMP_DB" "$TEMP_DB" "$TEMP_DB" | sqlin >/dev/null 2>&1
  "${COMPOSE[@]}" exec -T db rm -f "$REMOTE_BAK" >/dev/null 2>&1
  rm -rf "$TMP"
}
trap cleanup EXIT

echo "Verifying backup: $FILE"
if [[ "$FILE" == *.gz ]]; then gunzip -c "$FILE" > "$TMP/verify.bak"; else cp "$FILE" "$TMP/verify.bak"; fi

"${COMPOSE[@]}" exec -T db mkdir -p /var/opt/mssql/backup
"${COMPOSE[@]}" cp "$TMP/verify.bak" "db:${REMOTE_BAK}"

echo "1/4 Checking that the backup file itself is readable..."
printf "RESTORE VERIFYONLY FROM DISK = N'%s' WITH CHECKSUM;\nGO\n" "$REMOTE_BAK" | sqlin > /dev/null

echo "2/4 Restoring into the temporary database ${TEMP_DB} (the live database is not touched)..."
FILELIST="$(printf "RESTORE FILELISTONLY FROM DISK = N'%s';\nGO\n" "$REMOTE_BAK" | sqlin)"
DATA_LOGICAL="$(printf '%s\n' "$FILELIST" | awk -F'|' '$3=="D"{print $1; exit}')"
LOG_LOGICAL="$(printf '%s\n' "$FILELIST" | awk -F'|' '$3=="L"{print $1; exit}')"
if [ -z "$DATA_LOGICAL" ] || [ -z "$LOG_LOGICAL" ]; then
  echo "ERROR: could not read the list of files inside the backup. SQL Server said:" >&2
  printf '%s\n' "$FILELIST" >&2
  exit 1
fi
sqlin <<SQL > /dev/null
RESTORE DATABASE [$TEMP_DB] FROM DISK = N'$REMOTE_BAK'
  WITH MOVE N'$DATA_LOGICAL' TO N'/var/opt/mssql/data/$TEMP_DB.mdf',
       MOVE N'$LOG_LOGICAL' TO N'/var/opt/mssql/data/${TEMP_DB}_log.ldf',
       REPLACE, RECOVERY;
GO
SQL

echo "3/4 Checking database integrity (DBCC CHECKDB)..."
sqlin <<SQL > /dev/null
DBCC CHECKDB ([$TEMP_DB]) WITH NO_INFOMSGS;
GO
SQL

echo "4/4 Comparing row counts: backup vs live database"
counts() {
  sqlin <<SQL
SET NOCOUNT ON;
SELECT 'Users', COUNT(*) FROM [$1].dbo.Users
UNION ALL SELECT 'Salons', COUNT(*) FROM [$1].dbo.Salons
UNION ALL SELECT 'Bookings', COUNT(*) FROM [$1].dbo.Bookings
UNION ALL SELECT 'Reviews', COUNT(*) FROM [$1].dbo.Reviews
UNION ALL SELECT 'Migrations applied', COUNT(*) FROM [$1].dbo.__EFMigrationsHistory;
GO
SQL
}
BACKUP_COUNTS="$(counts "$TEMP_DB")"
LIVE_COUNTS="$(counts ZaynaDB)"
printf '  %-20s %10s %10s\n' "table" "backup" "live"
while IFS='|' read -r name backup_n; do
  [ -n "$name" ] || continue
  live_n="$(printf '%s\n' "$LIVE_COUNTS" | awk -F'|' -v n="$name" '$1==n{print $2; exit}')"
  printf '  %-20s %10s %10s\n' "$name" "$backup_n" "${live_n:-?}"
done <<< "$BACKUP_COUNTS"

echo
echo "RESULT: OK - $FILE restored, passed the integrity check and is consistent. The temporary database is being dropped; the live database was not touched."
