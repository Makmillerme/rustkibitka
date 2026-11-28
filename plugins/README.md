# Carbon plugins

Oxide-compatible `.cs` sources for FarmKibitka / **Hazyava**.

## First-party

| Plugin | Role |
|--------|------|
| `FarmRecyclerTypes` | Yellow/Green/Red rates; oil via MonumentsRecycler local offsets (no lab/silo spawn) |
| `FarmBlueprintFlux` | BP recycle + `/bpup` + AutoCombine; **не** вмикати `RegisterServerCraftRecipes` |
| `FarmWeaponModes` | Uzi / M16 / LR fire modes |
| `FarmBowRockets` | Admin bow rockets |
| `FarmAdmTool` | `/admtool` god+ammo+bots ignore |
| `FarmGatherRates` | Gather multipliers |
| `FarmLootRates` | Loot / BP fragment rates |
| `FarmStacks` | Resource stack sizes |

## Local-dev only (не деплоїти на VPS як фічі)

| Plugin | Role |
|--------|------|
| `LocalAmmo` | `/lammo` infinite ammo; optional hook з `FarmAdmTool` |
| `LocalGod` | `/lgod` + terrain rescue; optional hook з `FarmAdmTool` |

На прод VPS достатньо `FarmAdmTool` з `FallbackAmmo` / без Local*.

## Paid (Codefling) — не в git

| Потреба | Плагін | Docs |
|---------|--------|------|
| Page→Book UI на WB | **Craft Menu** | [`docs/paid-plugins/craft-menu.md`](../docs/paid-plugins/craft-menu.md) |
| Меню сервера | **ServerPanel** | [`docs/paid-plugins/server-panel.md`](../docs/paid-plugins/server-panel.md) |
| Іконки URL | Image Library (free) | `deploy/install-paid-plugins.ps1 -ImageLibrary` |

Файли: `third_party/paid/*.cs` → `deploy/install-paid-plugins.ps1`.

## Deploy

Copy into `server/runtime/carbon/plugins/` (local) or `/opt/rustkibitka/carbon/plugins/` (VPS), then `c.reload <Name>`.
