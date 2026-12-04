# VPS Rust deploy

- Live `/opt/rustkibitka`, clone `/opt/rustkibitka-src`.
- Code: `git push` then `bash /opt/rustkibitka-src/deploy/vps-update.sh`.
- **Game update (protocol mismatch):** `systemctl stop rustkibitka` → `steamcmd +app_update 258550` → `bash deploy/install-carbon.sh` → `systemctl start rustkibitka`. Do not touch `/srv/mtruck` / Docker.
- 2026-12-04: client kick "Wrong Connection Protocol" → Steam 258550 updated + Carbon production_build reinstalled; service active. Site/bot/Postgres untouched.
