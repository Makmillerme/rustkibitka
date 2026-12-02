# Deploy scripts

## Workflow (local-first)

1. Develop and test on this PC (`plugins/`, `deploy/`).
2. `git commit` + `git push` to `https://github.com/Makmillerme/rustkibitka.git`.
3. On the VPS: `bash /opt/rustkibitka-src/deploy/vps-update.sh` (code + plugin data from git).
4. Sync runtime configs/data from this PC (not in git): `powershell -File deploy\vps-sync-runtime.ps1 -Restart`.

Do **not** SCP plugins onto the live server in the normal cycle. Direct SSH edits are emergency-only.
`carbon/configs` and most of `carbon/data` stay on the machine that first generated them — without step 4 the VPS will keep old shop coords, CraftMenu settings, etc.

### One-time VPS git setup

```bash
# read-only deploy key for the private repo, then:
git clone git@github.com:Makmillerme/rustkibitka.git /opt/rustkibitka-src
bash /opt/rustkibitka-src/deploy/vps-update.sh
```

`vps-update.sh` pulls `main`, runs **Plugin Organizer** (`deploy/plugin-organizer.sh`)
to flatten `plugins/**/*.cs` (per `plugins/organizer/manifest.json`) into
`/opt/rustkibitka/carbon/plugins/`, syncs `deploy/lang/uk` → `carbon/lang/uk`,
and updates the systemd unit **without** automatic game restart.

Local flatten: `\deploy\plugin-organizer.ps1` → `server/runtime/carbon/plugins/`.

Canonical unit file: [`rustkibitka.service`](rustkibitka.service) (also mirrored under `systemd/`).

## Local Windows (this PC)

| Script | Role |
|--------|------|
| `plugin-organizer.ps1` | Flatten `plugins/**` → `carbon/plugins` (manifest) |
| `local-install.ps1` | SteamCMD + Rust + Carbon → `server/runtime/` |
| `local-start.ps1` | Start `RustDedicated.exe` from `.env.local` |
| `local-stop.ps1` | Stop that process |

Friend access (LAN / port forward only): [docs/local-friend-access.md](../docs/local-friend-access.md).

See [docs/local-windows.md](../docs/local-windows.md).

## VPS Linux (first install)

Run **only on the VPS**, as root, after a panel backup.

1. `install-steamcmd.sh` — SteamCMD + app `258550` → `/opt/rustkibitka`
2. `install-carbon.sh` — Carbon Linux Release over the game root
3. Copy `.env.example` → `/opt/rustkibitka/.env`, set a strong `RUST_RCON_PASSWORD`
4. Install `deploy/rustkibitka.service` (or `systemd/rustkibitka.service`), `daemon-reload`, enable — **when you approve start**
5. Clone repo to `/opt/rustkibitka-src` and use `vps-update.sh` for later updates

These scripts never modify `/srv/mtruck` or Docker containers.
