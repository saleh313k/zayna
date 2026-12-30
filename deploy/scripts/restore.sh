#!/usr/bin/env bash
# DESTRUCTIVE: replaces the current ZaynaDB with the contents of a backup file.
# Usage:   deploy/scripts/restore.sh backups/zaynadb_20260101T020000Z.bak.gz
# A safety backup of the current database is taken first, and you must type a confirmation phrase.
set -euo pipefail
cd "$(dirname "$0")/../.."

FILE="${1:-}"
if [ -z "$FILE" ] || [ ! -f "$FILE" ]; then
  echo "Usage: $0 <backup file (.bak or .bak.gz)>" >&2
  exit 1
fi
COMPOSE=(docker compose --env-file .env -f docker-compose.prod.yml)

echo "This will REPLACE the live database with: $FILE"
echo "Everything saved after that backup was made will be LOST (a safety backup of the current state is taken first)."
read -r -p "Type RESTORE ZaynaDB to continue: " answer
[ "$answer" = "RESTORE ZaynaDB" ] || { echo "Aborted."; exit 1; }

echo "Taking a safety backup of the current database..."
deploy/scripts/backup.sh

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
if [[ "$FILE" == *.gz ]]; then gunzip -c "$FILE" > "$TMP/restore.bak"; else cp "$FILE" "$TMP/restore.bak"; fi

echo "Stopping the application..."
"${COMPOSE[@]}" stop web api

"${COMPOSE[@]}" exec -T db mkdir -p /var/opt/mssql/backup
"${COMPOSE[@]}" cp "$TMP/restore.bak" db:/var/opt/mssql/backup/restore.bak

echo "Restoring..."
# The SQL below runs inside the container, where $MSSQL_SA_PASSWORD is defined (single quotes are intentional).
# shellcheck disable=SC2016
if ! "${COMPOSE[@]}" exec -T db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -Q "
ALTER DATABASE [ZaynaDB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE [ZaynaDB] FROM DISK = N'"'"'/var/opt/mssql/backup/restore.bak'"'"' WITH REPLACE, RECOVERY;
ALTER DATABASE [ZaynaDB] SET MULTI_USER;"'; then
  echo "ERROR: the restore FAILED (see the SQL error above)." >&2
  echo "Putting the database back into normal multi-user mode..." >&2
  # shellcheck disable=SC2016
  "${COMPOSE[@]}" exec -T db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -Q "ALTER DATABASE [ZaynaDB] SET MULTI_USER;"' || true
  "${COMPOSE[@]}" exec -T db rm -f /var/opt/mssql/backup/restore.bak || true
  echo "The application is still STOPPED. The safety backup taken at the start of this run is in backups/." >&2
  echo "Fix the cause and run this script again, or start the app unchanged with:  ${COMPOSE[*]} up -d api web" >&2
  exit 1
fi
"${COMPOSE[@]}" exec -T db rm -f /var/opt/mssql/backup/restore.bak

echo "Re-linking the application's database login..."
# A backup restored on a NEW server carries the app's database user mapped to the OLD server's login ("orphaned user").
# Re-map it to this server's login (created by init-db.sh); without this the app cannot sign in to the database.
# shellcheck disable=SC2016
"${COMPOSE[@]}" exec -T db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -d ZaynaDB -i /dev/stdin' <<'SQL'
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'zayna_app')
   AND EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'zayna_app')
    ALTER USER [zayna_app] WITH LOGIN = [zayna_app];
GO
SQL

echo "Starting the application..."
"${COMPOSE[@]}" up -d api web
echo "Restore finished. Check:  curl -fsS https://\$DOMAIN/health/ready"
