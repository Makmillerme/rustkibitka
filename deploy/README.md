# Deploy scripts

## Local Windows (this PC)

| Script | Role |
|--------|------|
| `local-install.ps1` | SteamCMD + Rust + Carbon → `server/runtime/` |
| `local-start.ps1` | Start `RustDedicated.exe` from `.env.local` |
| `local-stop.ps1` | Stop that process |

Friend access (LAN / port forward only): [docs/local-friend-access.md](../docs/local-friend-access.md).

See [docs/local-windows.md](../docs/local-windows.md).

## VPS Linux

Run **only on the VPS**, as root, after a panel backup.

1. `install-steamcmd.sh` — SteamCMD + app `258550` → `/opt/rustkibitka`
2. `install-carbon.sh` — Carbon Linux Release over the game root
3. Copy `.env.example` → `/opt/rustkibitka/.env`, set a strong `RUST_RCON_PASSWORD`
4. Install `systemd/rustkibitka.service`, `daemon-reload`, enable — **when you approve start**

These scripts never modify `/srv/mtruck` or Docker containers.
