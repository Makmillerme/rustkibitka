# 2026-12-02 MiniMapRound 1.1.0 (modified)
- Map image now from MapImageRenderer.Render(out w, out h, out bg, scale, lossy=false, transparent=false, oceanMargin=0). Signature checked with dnlib. Image size = worldsize*scale + 2*oceanMargin, north up, so margin 0 covers exactly the world. 2048 px PNG is about 5.4 MB. bg colour is used for the sea panel behind the map. Falls back to the old terrain shader (RenderFallback) if Render fails.
- Heading arrow: 16 PNGs (22.5 deg step) drawn in code (ArrowPng, 48 px, polygon supersampled 3x3, orange fill + dark outline), stored via FileStorage; sector = round(eyes yaw/22.5)&15 is part of PinKey. Orientation verified with a contact sheet (0=up, 90=right, clockwise).
- Monument names: TerrainMeta.Path.Monuments with shouldDisplayOnMap and displayPhrase.english (35 on seed 12345, e.g. Outpost, Bandit Camp, Airfield); drawn as children of the Map element (dot + outlined text) from zoom step 2 up; Aa button (roundmap.names) toggles per player.
- Zoom steps {fit, 2, 4, 8, 16}, default 2 (4x). Size default 170; ring (672x776 art, 168x194 ratio), buttons and grid cell scale with Size/140.
- HUB/MixCore button removed. Map centre quantized to whole pixels (Centre helper) so slow walking does not resend the map each tick.
- Old config deleted from server/runtime/carbon/configs so new defaults apply (config keys changed). Invisible vendor mark on the doc comment line restored after rewrite.
- Not verified visually in game. VPS untouched.
