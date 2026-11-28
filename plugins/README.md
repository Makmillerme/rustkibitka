# Carbon plugins

Oxide-compatible `.cs` sources for FarmKibitka / Hazyava.

| Plugin | Role |
|--------|------|
| `FarmRecyclerTypes` | Yellow/Green/Red rates; oil recyclers via MonumentsRecycler local offsets |
| `FarmBlueprintFlux` | BP recycle + `/bpup` page→book |
| `FarmWeaponModes` | Uzi / M16 / LR fire modes |
| `FarmBowRockets` | Admin bow rockets |
| `FarmAdmTool` | `/admtool` god+ammo+bots ignore |
| `FarmGatherRates` | Gather multipliers |
| `FarmLootRates` | Loot / BP fragment rates |
| `FarmStacks` | Resource stack sizes |
| `LocalAmmo` / `LocalGod` | Local-dev helpers |

Copy into `server/runtime/carbon/plugins/` (local) or `/opt/rustkibitka/carbon/plugins/` (VPS), then `c.reload <Name>`.
