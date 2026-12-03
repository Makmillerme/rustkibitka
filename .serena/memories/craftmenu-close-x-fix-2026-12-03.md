# CraftMenu close X fix 0.4.10 (2026-12-03)

## Wrong 0.4.9
`CloseUi` then `togglecrafting` → only our overlay gone, **native craft stayed open**, no rearm → next open broken. Also enlarged X hitbox (user rejected).

## Correct 0.4.10
- `inventory.togglecrafting` only (closes Crafting layer + native together).
- Clear `_open` / bench watch; **do not** DestroyUi before toggle.
- Rearm with `OpenUi` after **0.9s** (Crafting CUI wiped by client; plant for next Q).
- Close button size restored: `TL(RightW-36, 10, 26, 26)`, inset 6.

VPS loaded 0.4.10.