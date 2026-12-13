#!/usr/bin/env bash
set -euo pipefail

BACKUP_DIR="${BACKUP_DIR:-/opt/helloguest/backups}"
RETENTION_DAYS="${RETENTION_DAYS:-14}"
CONTAINER_NAME="${POSTGRES_CONTAINER:-deployment-postgres-1}"
TIMESTAMP="$(date -u +%Y%m%d_%H%M%S)"
DUMP_FILE="${BACKUP_DIR}/helloguest_${TIMESTAMP}.dump"

mkdir -p "${BACKUP_DIR}"
docker exec "${CONTAINER_NAME}" pg_dump -U "${POSTGRES_USER}" -d "${POSTGRES_DB}" -Fc > "${DUMP_FILE}"
gzip -f "${DUMP_FILE}"

# Remove backups older than retention window
find "${BACKUP_DIR}" -name "helloguest_*.dump.gz" -mtime +"${RETENTION_DAYS}" -delete

echo "Backup completed: ${DUMP_FILE}.gz"
