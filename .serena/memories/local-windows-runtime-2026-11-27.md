# Local Windows runtime

User chose option 1: local dedicated under `server/runtime/` (gitignored) inside the repo.

Scripts added:
- `deploy/local-install.ps1` — SteamCMD + app 258550 + Carbon.Windows.Release
- `deploy/local-start.ps1` / `local-stop.ps1`
- `.env.local.example` → copy to `.env.local`
- docs: `docs/local-windows.md`, `server/README.md`

Install completed 2026-11-27. steamcmd in `server/steamcmd/`, game in `server/runtime/`.

Bugfix: `Start-Process -ArgumentList` array splits on spaces so `Procedural Map` became `Procedural` -> scene load failed + NRE. Fixed `local-start.ps1` to build one quoted command line.

After fix: map generated (3500/12345), UDP 28015/28017 up, RCON 127.0.0.1:28016, Carbon 2.0.267 OK. Connect: `client.connect 127.0.0.1:28015`.