# CraftMenu fav stars (2026-12-03)

## 0.4.18 — AddUI NRE fix (rollback PNG)
FileStorage PNG on the grid Hit (`CuiImageComponent` **and** `CuiRawImageComponent` + Button ColorBlock) → client **RPC Error AddUI NRE**.

**Working stack:**
1. Cell + icon/veil (decor, blocksRaycast false where possible)
2. Transparent full-cell `.Hit` ABOVE icon → select
3. Corner `AddFavStar` (`assets/icons/star.png`): yellow if fav; else Normal α0 / Highlighted visible → hover only on the **corner**, not whole card

True whole-card hover star via custom PNG is unsafe on this client build — do not reintroduce without a proven CUI pattern.
`plugins/menus/data/craft_star_hover.png` unused by plugin for now.

## Header Улюблене
H=30 W=98 pad=12.

VPS: 0.4.18.