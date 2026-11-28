# Local Rust+ + InsideTerrain (2026-11-27)

## InsideTerrain Violation 200
- Cause: player saved underground `(190, -70, -946)` while terrain ~28.7. LocalGod blocked terrain kill → violation climbed to kick.
- Live fix: `antihack.terrain_protection 0` (also in `server/runtime/server/farmkibitka-local/cfg/server.cfg`).
- Plugin: LocalGod **v1.1.0** rescues underground spawn (`RescueFromTerrain`), chat `/lsurface`.

## Rust+
- Launch: `+app.port 28082` + `+app.publicip 160.238.124.22` from `.env.local` via `deploy/local-start.ps1`.
- Windows firewall rule: `FarmKibitka Rust+ companion 28082` (script `deploy/local-open-rustplus-firewall.ps1`, needs admin).
- Facepunch connectivity test requires **router TCP forward 28082 → this PC**. Without it: `Companion server is not enabled` / connectivity test failed.
- Check: RCON `app.info`. Docs: https://wiki.facepunch.com/rust/rust-companion-server
