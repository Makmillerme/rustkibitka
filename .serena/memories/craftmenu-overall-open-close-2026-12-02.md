# CraftMenu Overall hybrid 0.4.34 (2026-12-04)

## Architecture
- `UiLayer=Overall` (config migrates off `Crafting`).
- Root still clipped `RootMinY=0.14` / `RootMaxY=0.895` — native Clan/Contacts/Inventory + hotbar clickable.
- Q = `inventory.togglecrafting` (native chrome); FCM mounts on Overall via `OnClientCommand` sync + `/craft` `ShowCraftScreen`.
- `BeginIgnoreCraftCmd` avoids double toggle when we send togglecrafting ourselves.
- `ArmPlayer` no longer `OpenUi` on connect (would stick Overall on HUD).
- `SyncOverallCraftLifecycle` replaces look-based Crafting re-arm.

## Rollback
- Git before this: `13504ad` on origin/main (pushed).
