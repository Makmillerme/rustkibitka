# HazyavaBot (plugins/ai)

## Version 0.1.3
- Spawn order: `CreateEntity(..., startActive:false)` → `Spawn()` → then stamp `userID` / `displayName` (avoids ListHashSet duplicate `Name[userid]`).
- Detach from `sleepingPlayerList` / `activePlayerList` before Kill/Spawn; purge scans all three lists.
- `/bot spawn`, `/bot kill`, AdmPanel tile «Бот (гравець)»

## Admin defaults OFF (2026-12-03)
- **AdmCreative 1.4.0**: opt-in `_creativeOn` (was opt-out `_freeOff`). Session alone ≠ free craft/build/CreativeMode. No auto-Apply after reload.
- **AdmTool 1.8.3**: `OnPlayerRespawned` no longer re-enables creative/safeweapons.
- AdmCombat flags + AdmPanel ToggleMaster still reset OFF on session ON.
