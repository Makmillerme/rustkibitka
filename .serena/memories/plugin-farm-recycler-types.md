# FarmRecyclerTypes

**Version:** 1.2.9

## Placement
- Oil: MonumentsRecycler local offsets only (`oilrig_1` L6, `oilrig_2` L3). Missing oil key → refuse spawn (no water float).
- Land: `TryFindWallFloor` (wall-proximate floor hunt).
- Banned: lab / silo / desert / lighthouse / sphere / quarry (no custom spawn).
- Removed dead `PlaceMode.Lab` / `SiloGround` / oil raycast branch.

## Types
Yellow / Green / Red via RecyclerConfig reflection — unchanged.

## Ops
`farm.recyclertypes`, `farm.recyclerspawn`, `farm.recyclercleanjunk`.
