# CraftMenu 0.4.27 live sync + Stacks 1.1.1

**Дата:** 2026-12-03

## Stacks 1.1.1
- `cloth` → **2000** (ForceStack migrates old config)
- `metal.fragments` → **1000**
- Інше без змін (ores/smelted 5000, components 50)

## CraftMenu live sync
Проблема: bench timer лише `DrawDetail`; сітка рахувала Can тільки по ресурсах; після вивчання BP / зміни інвентаря меню не оновлювалось.

### Як має бути (ваніль)
Картки активні лише якщо є ресурси **і** верстак; список вивчених росте одразу; detail «Є» оновлюється з інвентарем.

### Фікс
- `CanCraftBp` / `CanCraftCustom`: MaxCraftable + EffectiveWorkbench (`TrackedWorkbench`)
- Open timer 0.35s: WB hysteresis + `LiveSig` (learned + grid can + detail resources + free) → `RefreshOpenMenu`
- Hooks: `OnTechTreeNodeUnlocked`, `OnPlayerStudyBlueprint` (delay), `OnItemAdded/RemovedFromContainer` (debounce)
- `RefreshOpenMenu`: cats + RefreshGridIfNeeded (або DrawGrid при зміні selection) + detail

VPS: CraftMenu 0.4.27 + Stacks 1.1.1 loaded.