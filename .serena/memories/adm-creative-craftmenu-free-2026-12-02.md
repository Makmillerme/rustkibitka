# Free craft / creative / CraftMenu (updated 2026-12-02 evening)

## User request
1) Real CreativeMode ON (no material pack), unlock all BPs, free craft without workbench, free build.
2) Block vanilla craft menu; use CraftMenu instead.

## Changes
- AdmCreative 1.3.0: `CreativeModeFlag=true` default, `AdminBuildMaterialPack=false`. ApplyFor sets CreativeMode. OnServerInitialized re-applies for active /at sessions (log: `CreativeMode ON ... IsInCreativeMode=True`). Removed ItemCrafter.CanCraft returning true — it fought CraftMenu's CanCraft=false (Carbon hook conflict). Free craft path = CraftMenu + IsFreeCraft API. PlayerBlueprints.CanCraft unlock path kept.
- CraftMenu 0.3.2: `BlockVanillaUserCraft=true`; no IsAdmin bypass; on vanilla CanCraft/OnItemCraft → RedirectToCraftMenu (opens CUI, 1.5s cooldown). FreeCraftOn skips workbench checks (enqueue + UI create button + wbLow warn).
- Runtime configs updated locally. Side effect of CreativeMode: hotbar may dim / hard to hold items (known Facepunch; previously disabled for that reason — user asked to turn it back on).
- VPS untouched.
