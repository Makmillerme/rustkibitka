# CraftMenu Overall + Q (open/close)

## Current (0.4.35, db0b742)
- `UiLayer = Overall` with clipped hole for Clan/Contacts/Inventory + hotbar.
- Q = native `inventory.togglecrafting` (tabs/belt stay vanilla under overlay).
- Hook must be **`OnClientCommand(Connection connection, string text)`** — NOT `(BasePlayer, string)` (never fired).
- On `inventory.togglecrafting`: OpenUi/CloseUi via NextTick; return null (do not block native).
- On `inventory.toggle`: CloseUi if open.
- `_ignoreCraftToggleCmd` ignores echo from `/craft` / `BeginIgnoreCraftCmd` (~0.4s).
- Do **not** OpenUi from Crafting look-detection (`SyncOverallCraftLifecycle`).

## Deployed
- Local `server/runtime` + VPS `/opt/rustkibitka` reloaded 0.4.35 (2026-12-04).
- Git: `db0b742`.

## Retest
Player presses Q → native craft chrome + Overall custom grid; Q again closes both.
