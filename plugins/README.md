# Carbon plugins (source tree)

Oxide-compatible `.cs` для FarmKibitka / **Hazyava**.

Carbon вантажить лише **плоский** `carbon/plugins/*.cs`. У репо — дерево категорій; збірка через **Plugin Organizer**.

```text
plugins/
  organizer/manifest.json   # контролер (карта файлів)
  admin/custom/             # наші адмін-тулзи
  admin/foss/               # FOSS admin stack
  menus/                    # CUI меню
  hud/                      # HUD (мінікарта та інше поверх гри)
  items/                    # предмети / скіни
  recipes/                  # рецепти / BP
  shop/                     # магазини
  rates/                    # gather/loot/stacks/recycler
  weapons/                  # режими вогню
  buffs/                    # бафи (поки порожньо)
```

## Organizer

1. Редагуєш `.cs` у папці категорії.
2. Новий файл — додай у [`organizer/manifest.json`](organizer/manifest.json).
3. Локально:

```powershell
.\deploy\plugin-organizer.ps1
```

VPS: `vps-update.sh` викликає `deploy/plugin-organizer.sh`.

Деталі: [`organizer/README.md`](organizer/README.md).

## Каталог

### admin/custom

| Plugin | Role |
|--------|------|
| `AdmTool` | `/at` майстер-режим; `/atsurface`, `/giveadmin` |
| `AdmPanel` | `/admin` — CUI панель тулзів (+ `/admin help`) |
| `AdmCombat` | god/ammo/NPC (коли режим ON) |
| `AdmCreative` | creative / free craft-build |
| `AdmCombat` | god/ammo/NPC ignore (коли `/at` ON) |
| `AdmCreative` | creative + free craft/build (коли `/at` ON) |
| `BowRockets` | `/br` ракети з лука (через `/at`) |

### admin/foss

| Plugin | Role |
|--------|------|
| `Vanish` | `/vanish` |
| `RemoverTool` | `/remove` |
| `AdminRadar` | `/radar` |
| `NTeleportation` | `/tp`, homes |
| `InventoryViewer` | `/viewinv` |
| `EntityOwner` | `/prod` |
| `Finder` | `/find` |
| `PlayerAdministration` | `/padmin` |

### menus / items / recipes / shop / rates / weapons

| Plugin | Folder | Role |
|--------|--------|------|
| `CraftMenu` | menus | `/craft` CUI |
| `MiniMapRound` | hud | кругла мінікарта з картою гри, стрілкою, назвами і мітками (позначки, команда, події), `/roundmap` (MixMods, змінений) |
| `GoldNugget` | items | золотий самородок |
| `Saltpeter` | items | селітра / порох у craft |
| `HazyavaBottle` | items | пляшка Газяви + лут |
| `HazyavaCap` | items | кришка Газяви |
| `AntiradSyringe` | items | антирад-шприц |
| `BlueprintFlux` | recipes | page→book / recycle |
| `HazyavaShop` | shop | автомат «Газява» |
| `GatherRates` | rates | gather |
| `LootRates` | rates | loot |
| `Stacks` | rates | стеки |
| `RecyclerTypes` | rates | рециклери |
| `UziAuto` | weapons | Uzi full-auto |
| `M16Modes` | weapons | M16 Burst↔Auto |

Адмін-команди: [`docs/admin-commands.md`](../docs/admin-commands.md).  
Скіни газяви: [`branding/stickers/README.md`](../branding/stickers/README.md).  
UK strings: `deploy/lang/uk/`.
