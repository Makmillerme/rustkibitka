# HazyavaBot (plugins/ai)

## Version 0.1.5
- Mortal: `OnEntityTakeDamage` forces `Hurt(..., useProtection:false)` then `Die` (disconnected player.prefab often ignores vanilla damage).
- Keep awake: `MakeDamageable` + `timer.Every(1.5s)` EndSleeping/EnablePlayerCollider (no connection → re-sleep → missed hitboxes).
- Ground plant raycast + onground (0.1.4).
- Spawn: CreateEntity(false) → Spawn → stamp userID.

## Admin defaults OFF
AdmCreative 1.4.0 opt-in; AdmTool 1.8.3.
