# VPS Rust deploy

- Live `/opt/rustkibitka`, clone `/opt/rustkibitka-src`.
- Code: `git push` then `bash /opt/rustkibitka-src/deploy/vps-update.sh`.
- Runtime parity: `deploy/vps-sync-runtime.ps1 [-Restart]` copies local `server/runtime/carbon/configs` (non-Farm*) + key data to VPS. Git does not include these.
- 2026-12-02: synced configs; HazyavaShop now Outpost (701.62, 27.09, 462.48) yaw 272.6. Server restarted and active. Do not touch `/srv/mtruck`.
