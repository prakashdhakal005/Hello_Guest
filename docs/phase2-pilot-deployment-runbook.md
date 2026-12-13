# Hello Guest — Phase 2 Pilot Deployment & Onboarding Runbook

## 1. Linux VPS Hardening Checklist
1. Create a non-root sudo user (`deploy`) and disable root/password SSH login in `/etc/ssh/sshd_config`:
   - `PermitRootLogin no`
   - `PasswordAuthentication no`
2. Enable UFW firewall allowing only SSH, HTTP, and HTTPS:
   ```bash
   sudo ufw default deny incoming
   sudo ufw default allow outgoing
   sudo ufw allow 22/tcp
   sudo ufw allow 80/tcp
   sudo ufw allow 443/tcp
   sudo ufw enable
   ```
3. Install `fail2ban`, `unattended-upgrades`, Docker Engine, and Docker Compose plugin.

## 2. Environment & Secrets Configuration
1. Copy `deployment/.env.example` to `deployment/.env`.
2. Generate strong cryptographic secrets (`openssl rand -base64 48`) for:
   - `POSTGRES_PASSWORD`
   - `JWT_SIGNING_KEY`
   - `QR_HMAC_KEY`
3. Set `FRONTEND_ORIGIN=https://app.yourdomain.in` and `COOKIE_SECURE=true`.
4. Provision TLS certificates via Certbot (`deployment/nginx/nginx.conf`) before switching production traffic to HTTPS.

## 3. Deploy & Apply Database Migrations
```bash
cd deployment
docker compose up -d --build
```
Verify readiness:
- `GET /health/live` -> `200 Healthy`
- `GET /health/ready` -> `200 {"status":"Ready"}` (verifies PostgreSQL connectivity)

## 4. Automated Backups & Restore Drill
- Schedule `deployment/scripts/backup-postgres.sh` daily via cron (`0 2 * * *`), encrypting dumps and syncing off-server with `rclone` to S3 / Backblaze B2.
- Schedule `deployment/scripts/health-monitor.sh` every 5 minutes via cron (`*/5 * * * *`) for disk-space (`>=80%`) and `/health/ready` alerts.
- Test restoration monthly on a staging database using `deployment/scripts/restore-postgres.sh`.

## 5. Mumbai Pilot Onboarding & 30-Day KPI Definitions
Use the **Pilot KPIs** screen (`/reports`) to track real measured data without synthetic telemetry:
1. **Registered Guests (Target: 250+):** Count of distinct active guest profiles. Use **Import CSV** on `/guests` to onboard existing spreadsheets with automatic E.164 normalization and QR generation.
2. **Birthday Reward Redemptions (Target: 15+):** Verified non-voided redemptions in the window.
3. **Repeat Customer Activity (Target: 20%+):** `Distinct guests with >= 2 visits / Distinct visiting guests` over the selected window.
4. **Staff Satisfaction (Target: 4.5/5+):** Genuine ratings submitted by restaurant staff/managers via **Rate Staff Experience** on `/reports`.
5. **WhatsApp Read Rate (Target: >70%) & Reservation Enquiries (Target: 30+):** Marked `Pending Telemetry` until Phases 3 & 4 are enabled.
