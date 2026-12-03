# CraftMenu fav stars + Улюблене button (2026-12-03)

## 0.4.13 card-hover star
Grid cell is a **Panel**, not a select button:
1. `AddStarReveal` — white star image under cover
2. `.Hit` full-cell button: `NormalColor=ColCell`, `HighlightedColor=transparent`, command `craftmenu.select` — on card hover cover clears → reveal star shows
3. Icon / veil / selection above cover
4. `AddFavStar` on top — click only toggles fav (yellow when on)

Selecting the card does **not** favorite.

## Header УЛЮБЛЕНЕ
Width **88px**, right inset **12px** (same as left icon inset). Star+label pads ~8px each side — no empty right strip.

VPS: 0.4.13 loaded.