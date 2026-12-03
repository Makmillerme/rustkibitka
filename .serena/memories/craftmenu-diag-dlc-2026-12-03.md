# CraftMenu paid unlocks + DLC (2026-12-03)

## 0.4.22
- App DLC only (`steamDlc` / NeedsSteamDLC), skip steamItem+redirect → dlcPool=41, skipped=193.

## 0.4.26
**Jungle / Item Store packs** — це `steamItem` + часто `isRedirectOf` + `NeedsSteamItem`, **не** `steamDlc`. Раніше всі відсікались.

### Catalog
- `IsSteamDlcCraft`: app DLC **або** steamItem/NeedsSteamItem (redirect дозволений).
- VPS: `base=434, paidUnlockPool=234, skippedOther=0`.

### Ownership
- `steamDlc.HasLicense(player)` / `PlayerOwnsDownloadableContent`.
- `steamItem`: `player.blueprints.CheckSkinOwnership(steamItem.id, player)` (не userID — EncryptedValue CS1503).

### Visibility / craft
- Paid pool: show/craft by `OwnsDlcFor` (без обовʼязкового tech-tree BP).
- Base: `HasUnlocked` як раніше.

### UI
- FramePadLeft 18 прибрано → рівний FramePad 8 (чорна смуга зліва).

Diag: `craftmenu.diag`.