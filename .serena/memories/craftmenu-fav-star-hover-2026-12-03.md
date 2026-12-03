# CraftMenu fav stars + Улюблене (2026-12-03)

## 0.4.14
**Center hover bug:** Icon/veil/selection/labels sat above the hover-cover and stole raycasts → star only on edges. Fix: `BlocksRaycast = false` on Icon (default), Labels, star reveal, veil, selection, outlines. Only `.Hit` cover + fav star button capture input.

**Улюблене button:** height **30**, width **98**, right inset **12**; star 16×16 vertically centered (`(favH-16)/2`).

## 0.4.13 card-hover layers
Panel cell → reveal star → `.Hit` cover (ColCell→clear on hover, select) → icon → fav star click = toggle only.

VPS: 0.4.14 loaded.