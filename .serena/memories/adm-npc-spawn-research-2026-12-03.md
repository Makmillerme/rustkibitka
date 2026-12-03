# AdmPanel NPC spawn (2026-12-03 → 3.1.1)

## Fixes
- Patrol heli: spawn at `player + Vector3.up * 60`, `Quaternion.identity`, `CreateEntity(..., true)`. Class is **PatrolHelicopter**, not BaseHelicopter — do not cast/kill on failed BaseHelicopter cast.
- Chinook (vehicles + ch47scientists): spawn ahead + ~12 m height.

## NpcDefs expanded
- Events: bradley, patrolheli, ch47sci
- Scientists: peacekeeper (peaceful look), roam/patrol/heavy/oilrig/cargo/bradley/arena/full/excavator
- Bandits: npc_bandit_guard, shopkeepers, conversationalist, boat/stables/waterwell shops
- Peaceful mission providers: outpost/bandit/fishing/stables/generic
- Hostile: tunnel + underwater dwellers

## Not vanilla
- True "player skin" HumanNPC (custom clothing/skins like a real player) = phase B / kits / BotSpawn-style — no stock prefab.

## Deploy
Commit `a694767` AdmPanel 3.1.1 → git push → `vps-update.sh` + reload AdmPanel.