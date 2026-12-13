#!/usr/bin/env bash
set -euo pipefail

if [ $# -lt 1 ]; then
  echo "Usage: $0 <path-to-backup.dump.gz>"
  exit 1
fi

BACKUP_FILE="$1"
CONTAINER_NAME="${POSTGRES_CONTAINER:-deployment-postgres-1}"

echo "Restoring ${BACKUP_FILE} into ${POSTGRES_DB}..."
gunzip -c "${BACKUP_FILE}" | docker exec -i "${CONTAINER_NAME}" pg_restore \
  -U "${POSTGRES_USER}" \
  -d "${POSTGRES_DB}" \
  --clean --if-exists --no-owner --no-privileges

echo "Restore completed successfully."
