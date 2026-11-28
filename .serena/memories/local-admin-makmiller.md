# Local admin

- Nickname: Makmiller
- Account id given: 654605320
- SteamID64 used: 76561198614871048 (= 76561197960265728 + 654605320)
- Granted via WebRCON: `ownerid ... "Makmiller" "local owner"` + `server.writecfg`
- Stored in `server/runtime/server/farmkibitka-local/cfg/users.cfg`
- User must reconnect for auth level to apply.
- In-game name observed: `po_p1suriky`
- Immortality: `plugins/LocalGod.cs` → `/lgod`
- Infinite ammo: `plugins/LocalAmmo.cs` v1.1 — **admins only** (authLevel >= 1). Refills selected `primaryMagazine.ammoType` in mag + inventory. `OnRocketLaunched` + NextFrame for rocket launchers. Toggle `/lammo`.