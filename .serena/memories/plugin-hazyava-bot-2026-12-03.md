# HazyavaBot (plugins/ai)

## Version 0.1.7
- **Skin/corpse:** set `userID` **before** `Spawn()` so living mesh + corpse use the same appearance seed (spawn-then-stamp left live model on default seed).
- `OnPlayerCorpseSpawned`: force `corpse.playerSteamID = bot.userID`.
- 0.1.6: no `Hurt()` in damage hook; kill via Reserved1+net.ID.
