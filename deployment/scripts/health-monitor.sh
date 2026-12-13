#!/usr/bin/env bash
set -euo pipefail

DISK_THRESHOLD="${DISK_THRESHOLD:-80}"
API_HEALTH_URL="${API_HEALTH_URL:-http://127.0.0.1/health/ready}"
SLACK_OR_WEBHOOK_URL="${ALERT_WEBHOOK_URL:-}"

send_alert() {
  local message="$1"
  echo "[ALERT] $(date -u +%Y-%m-%dT%H:%M:%SZ) - ${message}" >&2
  if [ -n "${SLACK_OR_WEBHOOK_URL}" ]; then
    curl -fsS -X POST -H "Content-Type: application/json" \
      -d "{\"text\":\"[Hello Guest VPS] ${message}\"}" \
      "${SLACK_OR_WEBHOOK_URL}" || true
  fi
}

USAGE_PCT=$(df -P / | awk 'NR==2 {gsub("%",""); print $5}')
if [ "${USAGE_PCT}" -ge "${DISK_THRESHOLD}" ]; then
  send_alert "Disk usage is at ${USAGE_PCT}% (threshold ${DISK_THRESHOLD}%)."
fi

if ! curl -fsS --max-time 5 "${API_HEALTH_URL}" >/dev/null; then
  send_alert "API readiness check failed at ${API_HEALTH_URL}."
  exit 1
fi

echo "[OK] Disk=${USAGE_PCT}% | API Ready"
