# MiniMapRound 1.4.1: UI layer (2026-12-02)

- Minimap, ring, buttons, grid text, dim and the open button were parented to `Overlay`, which draws over the vanilla inventory and menus. Now every parent is `_config.Layer`, default `Hud` (under menus and the inventory). Config key `UI layer (Hud sits under menus and the inventory, Overlay covers them)`; empty value falls back to Hud.
- Other plugins: AdmPanel and CraftMenu use `Overlay`, so they stay above the minimap.
- Layer order assumption (Overall > Overlay > Hud.Menu > Hud > Under) is from the Rust CUI docs; visual check by the user pending. If clicks on the buttons or the layer behave oddly in game, try `Hud.Menu` or switch back to `Overlay` in the config.
- Compile OK, deployed locally. VPS untouched.
