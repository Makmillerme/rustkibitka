# FarmGoldNugget 1.0.0 (2026-12-01)

Separate plugin. FarmSaltpeter.cs was not edited.

Carrier is coal, skin 3849049352, display name Золотий самородок. Saltpeter stays skin 3848576658 on the same shortname. CanStackItem returns false only when exactly one side is a nugget, so saltpeter stacking rules stay in FarmSaltpeter.

Drop: 1.5% (config ChancePercent, the 1-2% band) on OnDispenserGather and OnDispenserBonus when the gathered item is metal.ore, sulfur.ore, or stones. One nugget per successful roll. Chat line to the miner.

Not recycled. Item actions other than drop are blocked, same idea as saltpeter, but only for this skin. Admin: /givenugget [amount] [player], perm farmgoldnugget.admin.

Loaded on the local server. VPS was not touched.
