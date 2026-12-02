# 2026-12-01: Players tab search/inventory + vanilla crates

- AdmPanel `Input()` helper: added `NeedsKeyboard = true` on CuiInputFieldComponent. Without it no text could be typed (affected Players search, Reason, new give-item query). Search still applies on Enter only (CUI limitation).
- AdmPanel Players tab: new inventory manager (UiState.InvMode/InvSel/GiveQuery/GiveItem/GiveQty). Button "Керувати інв." (action `invui`) swaps the detail card to `BuildPlInventory`: main 6x4, belt 6, wear 8 grids with item icons; select an item -> Забрати собі (`take`, admin.GiveItem), Викинути (`drop`, item.Drop at target), Видалити (`del`, 2-click confirm key `invdel:<uid>`). Give item: query (name/shortname) -> up to 4 candidates -> qty x1/10/100/1000 -> `admpanel.give` (splits by def.stackable). Works for sleeping players too (FindTarget). Commands: admpanel.inv/invsel/invact/giveq/givepick/giveqty/give. Native `/viewinv` kept as "Нативний вигляд".
- `BasePlayer.GiveItem` returns void in this Rust build (no `!GiveItem`). Item uid: `item.uid.Value`.
- LootRates: default `Enabled=false` (config also false) -> vanilla crate/barrel loot. Gazyava bottles come from HazyavaBottle.OnLootSpawn (independent, unchanged). Already-spawned crates keep modified loot until respawn.
- Deployed via plugin-organizer; AdmPanel v3.0.0 compiled and loaded.
- VPS not touched.
