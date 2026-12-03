# AdmPanel NPC spawn

## Version
**3.1.5** — UA titles + item icons; shopkeeper/mission killable when admin-spawned.

## Why mission NPCs looked immortal
`NPCShopKeeper` / `NPCMissionProvider` (Мисливець, Містер Людина-місія) ignore normal damage. Monument ones stay that way. AdmPanel tags only its spawns and forces `Hurt(dmg, Bullet, attacker, useProtection: false)` in `OnPlayerAttack`, returning true to cancel vanilla no-op.

## Catalog
NpcDefs titles are Ukrainian in-game style; icons via item shortnames + `ResolveNpcIcon` fallback.

displayName set from Title on spawn.

## AI folder (future `plugins/ai`)
Best bases: roam/patrol/heavy scientists, bandit_guard, tunnel/underwater dwellers, peacekeeper.
Avoid shopkeepers/missionproviders as combat AI base.