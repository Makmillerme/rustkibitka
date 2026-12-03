# HazyavaBot (plugins/ai)

## Version 0.3.0
- **Nameplate:** `_displayName` reflection + `persistance.SetPlayerName` + `ApplyPresence` (EndSleeping, activePlayerList).
- **Team:** `/bot team` + auto-join on `OnTeamInvite` / `OnTeamMemberInvite` via `CreateTeam()` + `AddPlayer`.
- **Retaliate:** `HazyavaBotBrain` faces attacker, equips/fires AttackEntity; starter `pistol.semiauto` + ammo after Strip.
- Damage still direct HP (no `Hurt()` recursion).

## History
- 0.2.0 discover/kill + spawn primary/fallback + corpse stamp.
- 0.1.x Carbon duplicate-key / kill-after-reload issues.
