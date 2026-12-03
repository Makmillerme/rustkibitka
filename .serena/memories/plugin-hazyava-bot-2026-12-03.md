# HazyavaBot (plugins/ai)

## Version 0.1.4
- Ground plant: raycast Terrain/World/Construction/Deployed; `EndSleeping()` + `modelState.onground` + `syncPosition` (fixes floating sleeper pose).
- Spawn order: `CreateEntity(..., false)` → `Spawn()` → stamp `userID`/`displayName`.
- `/bot spawn`, `/bot kill`, AdmPanel «Бот (гравець)»

## Admin defaults OFF
- AdmCreative 1.4.0 opt-in `_creativeOn`; AdmTool 1.8.3 no respawn re-enable.
