# CraftMenu fav stars (2026-12-03)

## 0.4.15 — center hover fix
Facepunch item icons **ignore** `blocksRaycast: false` (still steal raycasts). Opaque hover-cover under the icon therefore only worked on the edges.

**Stack now:**
1. Cell panel + icon/veil/selection (decor)
2. Soft ghost star (if not fav) `Color 1 1 1 0.55`
3. **Transparent full-cell `.Hit` ABOVE icon** → select; owns center raycasts
4. Fav star button on top → click toggles yellow fav

True “show only while hovering card” is not possible once hit is above the icon without always showing a ghost. Ghost is the compromise.

## Header Улюблене
H=30 W=98 pad=12; star vertically centered.

VPS: 0.4.15 loaded.