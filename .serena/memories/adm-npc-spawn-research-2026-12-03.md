# AdmPanel NPC spawn

## Version
AdmPanel **3.1.4** loaded on VPS (2026-12-03).

## Admin-spawned only (`_adminSpawnedNpcs`)
- HP 150 (heavy 300, dweller 175) — killable
- Movement via Gen2 `Rust.Ai.Gen2.RustNavMeshAgent`: `WarpToWorldPosition`, `SetDestinationFacing(dest, facing, 1f, null)`, reflection `SetNavMeshEnabled`
- Brainless shopkeepers: wander every 8s
- Monument/RT NPCs never tagged

## Compile note
Do **not** use Unity `NavMeshAgent` / `NPCPlayer.EnableNavAgent` — CS1061/CS0029 on current Rust.

## Related
AdmTool **1.8.1** FOSS re-grant after hot-reload.