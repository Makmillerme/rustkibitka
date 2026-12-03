# AdmPanel NPC spawn — фаза A (2026-12-03)

**AdmPanel 3.1.0:** вкладка спавну **«НПС»** (`SpawnCats` key `Npc`).

## Entries (`NpcDefs`)
- Bradley APC — `bradleyapc.prefab`
- Патрульний гелікоптер — `patrolhelicopter.prefab` (y = ground+45)
- Scientists: roam, patrol, heavy, oilrig, cargo, bradley, bradley_heavy, arena, full_any

Id: `npc:<key>`; пошук включає `_npcs`; `CmdSpawn` → той самий CreateEntity шлях що й техніка.

## Далі
- B: кіти на spawned scientists
- C: Helli-like bots

RoadBradleyGuard прибрано з репо/VPS за запитом (згадки); у `server.cfg` лишається `eventschedulewipeoffset.event_hours_before_wipe 0`.