# HazyavaBot (plugins/ai)

## Version 0.2.0
- **Discover/kill:** `Object.FindObjectsOfType<BasePlayer>(true)` (+ Resources fallback) like HumanNPC — not only allPlayerList.
- **Marker:** nested `HazyavaBotTag` MonoBehaviour + `Flags.Reserved1`.
- **Kill:** `KillMessage()` then `Kill()`; `/bot kill [name]` filters displayName; no blind Clear of survivors on name filter.
- **Spawn:** primary Create → tag + userID → Spawn; on `ArgumentException` fallback Spawn-then-stamp (Carbon duplicate-key).
- **Damage:** direct health write + `_dmgGuard` (never `Hurt()` from OnEntityTakeDamage).
- **Corpse:** `OnPlayerCorpseSpawned` stamps `playerSteamID`.

## History
- 0.1.7 userID-before-Spawn alone → duplicate key on VPS.
- 0.1.6 Spawn-then-stamp worked; kill failed after reload (HashSet-only).
