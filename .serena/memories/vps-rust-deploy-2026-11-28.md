# VPS Rust deploy 2026-11-28

## Host
`mtruck-main` → `root@173.242.62.135` (vps-60014). Cohabits with Docker mtrucklending / m-truck-bot / postgres — untouched.

## Install
- Path: `/opt/rustkibitka` (Steam 258550 + Carbon Linux Release)
- User: `rustkibitka`
- systemd: `rustkibitka.service` (enabled), MemoryMax=8G, ExecStart=`carbon.sh`
- Env: `/opt/rustkibitka/.env` — maxplayers=20, hostname Hazyava Rust, RCON 127.0.0.1:28016
- Ports: UDP 28015 game, UDP 28017 query (ufw allow); RCON localhost only
- Identity cfg: `server/farmkibitka/cfg/server.cfg` includes `powergrid.simulatepowerplantfuses 1`

## Plugins deployed (no LocalGod/LocalAmmo)
FarmAdmTool, FarmBlueprintFlux, FarmBowRockets, FarmGatherRates, FarmHazyavaSoda v1.1.2 (8%/15%, TestGuaranteedLoot=false), FarmLootRates, FarmRecyclerTypes, FarmStacks, FarmWeaponModes

## Connect
`client.connect 173.242.62.135:28015`

## Ops
- Logs: `journalctl -u rustkibitka -f`
- Restart: `systemctl restart rustkibitka`
- RCON password: only in `/opt/rustkibitka/.env` (do not commit)
