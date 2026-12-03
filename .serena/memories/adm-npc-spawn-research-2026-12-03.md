# AdmPanel NPC spawn

## Versions
- AdmPanel **3.1.2** — admin-spawned NPCs mortal + movable
- Spawn heli/chinook fix in 3.1.1

## Admin-spawned only (`_adminSpawnedNpcs`)
- After `CreateEntity` + `Spawn` for `NPCPlayer`: HP 150 (heavy 300, dweller 175), `EnableNavAgent`, NavMesh warp
- Brainless shopkeepers/mission NPCs: wander timer every 8s `NavAgent.SetDestination`
- Monument/RT NPCs never tagged — stay vanilla immortal/stationary
- Cleanup on `OnEntityKill` / Unload

## Not vanilla
True player-skin HumanNPC = phase B.