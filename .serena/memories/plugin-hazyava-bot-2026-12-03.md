# HazyavaBot (plugins/ai)

## Version 0.1.6
- **Crash fix:** `OnEntityTakeDamage` must NOT call `Hurt()` (re-entrancy hung dedicated → Timed Out). Direct `health` write + `Die`/`Kill` + `_dmgGuard`.
- **Kill fix:** track `net.ID` + `Flags.Reserved1`; `/bot kill [ім'я]` scans all player lists via `IsOurBotEntity` (not only in-memory steam HashSet).
- Awake/collider + ground plant kept from 0.1.4/0.1.5.

## Note
Fake `player.prefab` has no connection; vanilla re-sleeps it. KeepBotsAwake every 2s.
