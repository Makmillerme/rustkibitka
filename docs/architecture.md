# Architecture

## Naming

- **FarmKibitka** — Rust `+server.hostname` (what players see).
- **Farm Kibitka — a house for farming** — `+server.description`.
- Linux hostname stays whatever the VPS has (`vps-60014`); do not rename the OS host for the game.

## Processes on the shared VPS

```
[players] --UDP 28015--> RustDedicated (via carbon.sh / Doorstop)
[admin]   --SSH tunnel--> RCON 127.0.0.1:28016

Existing (do not touch):
  nginx → mtrucklending :3002
  m-truck-bot
  postgres / pgbouncer / pg_backup
```

## Resource budget (Shared 12G, no swap)

| Workload | Target RAM |
|----------|------------|
| Site + bot + Postgres (idle) | ~0.5–0.8 GiB |
| Rust + Carbon vanilla | ≤ 6–8 GiB |
| Headroom / OS | rest |

Defaults: `worldsize=3500`, `maxplayers=40`.

## Plugin stack (local + VPS)

- First-party: `plugins/Farm*.cs` (Carbon).
- Books UI: **Craft Menu** (paid) — page→book at workbench; `/bpup` backup. See `docs/paid-plugins/`.
- Server menu: **ServerPanel** (paid) — UA pages in `docs/paid-plugins/hazyava-menu-ua.md`.
- Local-only: `LocalAmmo` / `LocalGod` — не деплоїти на VPS як фічі.
- Paid `.cs` живуть у `third_party/paid/` (gitignore) → `deploy/install-paid-plugins.ps1`.

## Deploy flow (planned)

1. Manual backup in Hosting Ukraine panel.
2. `deploy/install-steamcmd.sh` → Steam app `258550` under `/opt/rustkibitka`.
3. `deploy/install-carbon.sh` → extract Linux Release over game root; `ExecStart` = `carbon.sh`.
4. `systemd/rustkibitka.service` + `.env`.
5. Firewall: open UDP 28015; keep RCON on localhost.
