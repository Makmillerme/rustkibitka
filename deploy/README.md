# Deploy scripts

Run **only on the VPS**, as root, after a panel backup.

Order:

1. `install-steamcmd.sh` — SteamCMD + app `258550` → `/opt/rustkibitka`
2. `install-carbon.sh` — Carbon Linux Release over the game root
3. Copy `.env.example` → `/opt/rustkibitka/.env`, set a strong `RUST_RCON_PASSWORD`
4. Install `systemd/rustkibitka.service`, `daemon-reload`, enable — **when you approve start**

These scripts never modify `/srv/mtruck` or Docker containers.
