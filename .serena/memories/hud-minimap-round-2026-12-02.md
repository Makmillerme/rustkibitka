# MiniMapRound

## 1.7.0 (2026-12-04)
Monument labels follow the **client language** (`global.language` / connection.language).
- Spots store `displayPhrase.token` + English fallback.
- `LoadGamePhrases()` reads `assets/localization/{lang}/*.json` via `AssetBundleBackend` (31 langs on local test).
- `SpotLabel(player, spot)` resolves per player; rebuilds on language change via `SyncSpots` in `Mark()`.
- Fallback: English phrase / token if lang missing.

## Prior
MixMods base + rustkibitka vanilla MapImageRenderer, heading arrows, zoom, names toggle, marks. Stable Mark() updates without full rebuild flicker.
