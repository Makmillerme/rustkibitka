# CraftMenu fav stars (2026-12-03)

## 0.4.19 — restore working 0.4.15 stack (no FileStorage)
0.4.16–0.4.17 FileStorage PNG on Hit → **client AddUI NRE** → mass disconnects (Huggy Wuggy, Skilet, Kostochka) until 0.4.18 stripped PNG.

**Stable stack (back):**
1. Cell + icon/veil
2. Soft ghost `AddStarReveal` (`assets/icons/star.png` α0.55) if not fav
3. Transparent full-cell `.Hit`
4. Corner `AddFavStar` (yellow if fav)

Do **not** put FileStorage PNG + ColorBlock on Hit again.

## Cargo plane (same day)
`[event] assets/prefabs/npc/cargo plane/cargo_plane.prefab` at 12:50:54 — vanilla airdrop cargo plane, not a plugin.

VPS: 0.4.19.