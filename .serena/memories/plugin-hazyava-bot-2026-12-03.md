# HazyavaBot (plugins/ai)

## Purpose
Custom bots on `assets/prefabs/player/player.prefab` — full player inventory (wear/belt/main) for future AI.

## Commands
- `/bot spawn [name]` — spawn near admin
- `/bot kill` — remove all our bots
- Perm: `hazyavabot.admin` (also IsAdmin)

## API
`SpawnNearAdmin(BasePlayer admin, string displayName)` → bool (AdmPanel Call)

## Bot IDs
Reserved `90000000000000000`–`90000000000099999`

## Manifest
`plugins/organizer/manifest.json` → category `ai` → `HazyavaBot.cs`

## Note
AdmPanel 3.2.0 routes player.prefab tile to this plugin. Shopkeepers/mission NPCs removed from spawn tab.