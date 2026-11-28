# FarmKibitka

Dedicated **Rust** server configs, deploy scripts, and Carbon plugins.

| | |
|---|---|
| **Hostname (browser name)** | `Hazyava` |
| **Description** | (див. `server/cfg` / `.env.local`) |
| **Mod framework** | Carbon + Farm* plugins |
| **VPS** | Hosting Ukraine Shared CPU VPS 12G (`173.242.62.135`) — coexists with site + Telegram bot |
| **Install path (VPS)** | `/opt/rustkibitka` |
| **Local path (Windows)** | `server/runtime/` (gitignored) |

> **Hostname** in Rust = the name shown in the server browser / friends list. Not the Linux machine hostname (`vps-60014`).

## Repo layout

```
deploy/              # VPS shell scripts + local Windows *.ps1
systemd/             # VPS unit template
server/cfg/          # example cfg (tracked)
server/runtime/      # local Steam+Rust+Carbon (gitignored binaries)
plugins/             # first-party Carbon C# (Farm*)
third_party/paid/    # licensed Craft Menu / ServerPanel (.cs gitignored)
docs/                # ops + paid-plugins setup
```

Paid UI stack: [docs/paid-plugins/](docs/paid-plugins/) + `deploy/install-paid-plugins.ps1`.
Local-only helpers: `LocalAmmo` / `LocalGod` — не на VPS як фічі.

## Safety

This VPS already runs production site + bot + Postgres. Do **not** delete Docker containers, `/srv/mtruck/**`, or databases. Rust on VPS must live under `/opt/rustkibitka`.

See `.cursor/rules/vps-cohabitation-safety.mdc`.

## Local Windows test (no VPS needed)

```powershell
.\deploy\local-install.ps1          # once — large download into server/runtime/
Copy-Item .env.local.example .env.local
.\deploy\local-start.ps1
.\deploy\local-stop.ps1
```

Details: [docs/local-windows.md](docs/local-windows.md).

## VPS workflow

1. Edit configs / plugins here; test locally.
2. Commit to git.
3. Deploy to the VPS when ready (`deploy/install-*.sh` — not run until you approve).

Secrets: `.env` on VPS, `.env.local` on PC — neither is committed.

## Status

Local scripts ready. Game files **not** installed on the VPS yet. Run `local-install.ps1` when you want binaries on disk.
