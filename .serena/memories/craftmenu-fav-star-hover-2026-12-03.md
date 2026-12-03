# CraftMenu fav stars (2026-12-03)

## 0.4.17 — AddUI NRE fix
`CuiImageComponent { Png = crc }` → client **RPC Error AddUI NRE** in CommunityEntity.
Must use **`CuiRawImageComponent { Png = _starHoverPng }`** (same as MiniMapRound) on the Hit element with Button ColorBlock for hover tint.

## 0.4.16 — hover-only star
`EnsureStarHoverPng()` + `StoreByCrc` + `craft_star_hover.png` (star TL). Removed `AddStarReveal` ghost.

## Header Улюблене
H=30 W=98 pad=12.

VPS: 0.4.17 loaded, crc logged.