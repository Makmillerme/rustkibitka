# CraftMenu fav stars (2026-12-03)

## 0.4.16 — hover-only star
True hover-only via full-cell `.Hit` + `craft_star_hover.png` (128², opaque star top-left ~7–28px, rest transparent):
- `EnsureStarHoverPng()` loads `carbon/data/craft_star_hover.png` with **`FileStorage.server.StoreByCrc`** (post-Nov 2025; old `Store(bytes,type,id)` → CS1501).
- `AddCardHit`: Button `NormalColor` α0 / `HighlightedColor` α0.95 tints the PNG → star appears only on card hover.
- Removed always-on `AddStarReveal` ghost.
- Fav corner button still toggles yellow fav on top.

Repo: `plugins/menus/data/craft_star_hover.png` → organizer → `carbon/data/`.

## 0.4.15 — center hover fix (superseded)
Item icons ignore `blocksRaycast:false`; transparent Hit above icon was required. Ghost was temporary compromise.

## Header Улюблене
H=30 W=98 pad=12; star vertically centered.

VPS: 0.4.16 loaded, log `Star hover PNG ready crc=…`.