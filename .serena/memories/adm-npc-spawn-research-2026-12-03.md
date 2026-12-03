# AdmPanel NPC spawn

## 3.2.2
- Tile **Бандит (без одягу)** (`npc:bandit_bare`): same `npc_bandit_guard` prefab; `StripNpcWear` after spawn (NextTick + 0.5s) + `SV_ClothingChanged`.
- `ConfigureAdminSpawnedNpc(ent, SpawnEntry)` now takes full entry.

## player.prefab skin mismatch
Living mesh seed vs corpse `playerSteamID` — HazyavaBot must set `userID` before Spawn (primary) or stamp corpse; fallback Spawn-then-stamp can still desync looks.
