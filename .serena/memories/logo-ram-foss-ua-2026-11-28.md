# Logo / RAM / FOSS UA / admin build (2026-11-28 night)

## Branding VPS
- `deploy/rustkibitka.service` now passes `+server.logoimage` / `+server.headerimage` from `.env`.
- Live: logo `https://files.catbox.moe/hfy2t1.jpg`, header `https://files.catbox.moe/k94k6m.jpg`, hostname Hazyava Rust.
- Unit installed to `/etc/systemd/system/rustkibitka.service`.

## RAM
- `RUST_TICKRATE=20` (was 30). worldsize still 3500 (no wipe).
- After restart: ~6.6 GiB used / ~4.6 GiB available (was ~8.1 / 3.1).
- MemoryMax=8G unchanged.

## FarmAdmTool v1.4.4
- CreativeMode for admins; `AdminBuildMaterialPack=false` (no real wood/stone stacks).
- Free place/upgrade/craft hooks unchanged.
- Config on VPS forced pack=false.

## FOSS Ukrainian
- `deploy/lang/uk/*.json` + `/opt/rustkibitka/carbon/lang/uk/` for Vanish, RemoverTool, AdminRadar, InventoryViewer, PlayerAdministration, Finder, EntityOwner (NTeleportation already had uk).

## Commands reminder
`/vanish` `/remove` `/radar` `/tp` `/padmin` `/viewinv` `/find` `/at` `/giveadmin`
