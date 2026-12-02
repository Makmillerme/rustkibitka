# MiniMapRound UI layer (2026-12-02)

- 1.4.1: all parents moved from `Overlay` to `_config.Layer` (default Hud) because Overlay covered vanilla menus.
- 1.4.2: user wants the map ABOVE the vanilla inventory but UNDER other (plugin) menus. Default layer is now `Hud.Menu` (Vanish.cs already uses it). Plugin menus AdmPanel and CraftMenu use `Overlay`, which is above Hud.Menu. Order assumed: Overall > Overlay > Hud.Menu > Hud > Under.
- Config key `UI layer (Hud under the inventory, Hud.Menu over the inventory but under plugin menus, Overlay over everything)`; empty -> Hud.Menu. If the inventory still hides the map, the inventory is above Hud.Menu on this build: no CUI layer between it and Overlay would help then; use Overlay and accept covering plugin menus, or hide the map while a plugin menu is open.
- Visual check by the user pending. VPS untouched.
