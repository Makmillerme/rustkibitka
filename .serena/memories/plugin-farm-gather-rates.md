FarmGatherRates v1.0.0

## Purpose
Server-wide 2x gather for farm: trees/ore/corpses, collectibles (hemp/cloth), growables, quarry.

## Config
`server/runtime/carbon/configs/FarmGatherRates.json`
- DefaultMultiplier = 2
- PerResource overrides (wood, stones, metal.ore, hq.metal.ore, sulfur.ore, cloth, …)
- Toggles: ScaleDispenserGather/Bonus, Collectibles, Growables, Quarry

## Hooks
- OnDispenserGather / OnDispenserBonus
- OnCollectiblePickup(CollectibleEntity, BasePlayer)
- OnGrowableGathered
- OnQuarryGather

## Chat
`/grate` or `/gatherrate` — status

## File
plugins/FarmGatherRates.cs → carbon/plugins/
