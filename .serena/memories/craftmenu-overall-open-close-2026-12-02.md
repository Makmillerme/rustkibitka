# CraftMenu open/close (Q)

## Root cause (2026-12-04)
`inventory.togglecrafting` is a **client-only** F1 command. It never reaches `ConsoleNetwork.OnClientCommand`, so `OnClientCommand` **cannot** detect Q. Overall hybrid 0.4.34–0.4.35 was broken by design.

## Current (0.4.36)
- Parent CUI to **`Crafting`** layer again (migrate Overall/Overlay → Crafting in LoadConfig).
- `ArmPlayer` → `OpenUi` pre-install; Q creates Crafting and shows children.
- `/craft`: togglecrafting + mount delays 0.25s / rebuild 0.55s (`_craftLayoutPass`).
- `ReArmClosedMenus` every 0.5s: on leave look-freeze, soft-clear stale `_open` + `OpenUi` for next Q.
- Clipped `RootMinY`/`RootMaxY` keeps Clan/Contacts/Inventory + belt clickable.
- Do **not** rely on OnClientCommand for Q.

## Docs
rust_docs + Crucible: inventory.togglecrafting = client UI only.
