# 2026-12-01 (3)
- Caret invisible cause: Unity places the InputField caret as FIRST sibling of the text; the dark background panel was a sibling, so it hid the caret. `Input()` now creates the box (ColInput) as PARENT of placeholder+field (like CraftMenu); rt = outer box. Call sites no longer draw their own ColInput panel.
- Rule: console commands must not be prefixes of one another (admpanel.inv / admpanel.give were dead because invsel/giveq existed). Renamed: admpanel.invmode, admpanel.dogive. Check this for any new command.
- Spawn tab split into layers (UiSpCats/UiSpTop/UiSpQty/UiSpPg/UiSpGrid) with `RefreshSpawn(p,cats,qty,pager,grid)`; qty change redraws only chips (cards no longer show qty), page/cat/search redraw grid+pager. New pager: first/prev/n of m/next/last via `admpanel.sppage first|last|<delta>`. Clearing search needs a full body refresh to empty the box.
- Players tab: list width PlListW=280, detail width PlDetailW. Inventory mode: left = main/belt/wear grids (46px cells), right = selected item (Drop/Delete row, Take below) + give item (query, up to 6 candidates, qty chips, big give button).
- VPS not touched.
