# CraftMenu 0.4.1: Q via Crafting layer (2026-12-02)

Remote bind/input.bind is blocked by Facepunch (confirmed by Craft UI / Orange on uMod). Server cannot make Q run craftmenu.toggle.

Working approach:
- Leave Q as inventory.togglecrafting (BindCraftKey=false).
- Parent the full menu to CUI layer Crafting with opaque backdrop + NeedsCursor.
- That layer is visible only while the craft screen is open, so Q shows our menu over vanilla.
- Client deletes Crafting CUI when the screen closes. ReArmClosedMenus (eye unlock) + ScheduleRearm after close button reinstall it for the next Q.
- /craft and side button call inventory.togglecrafting after OpenUi.
- CanCraft/OnItemCraft still return false (vanilla queue blocked).
- Do NOT close the native screen while using Crafting-layer parenting — that screen is what makes our UI visible.

VPS untouched.
