# CraftMenu 0.3.7: vanilla craft blocked (2026-12-02)

0.3.6 parented the whole menu to CUI layer Crafting. The client deletes that layer when the crafting screen closes, and _open stayed true, so the menu appeared once and the next Q was vanilla.

0.3.7:
- Menu root is Overlay again (cursor + blur). Close only destroys our UI.
- CanCraft and OnItemCraft return false for everyone except craftmenu.bypass. ShutVanillaAndOpen does EndLooting + inventory.togglecrafting once per 0.8s (both hooks fire for one click; a second toggle would reopen vanilla) then OpenUi.
- On connect, bind/input.bind q to `chat.say /craft` (client may ignore it). Restored to inventory.togglecrafting on leave.
- FCM.Shield is a fullscreen button on the Crafting layer. Redrawn while the player is looking around (the screen freezes the camera, so we do not redraw while it is open). Any click runs craftmenu.fromcraft.
- Side button КРАФТ: Hud → craftmenu.open, Inventory layer → craftmenu.frominv (closes the inventory, then opens the menu).
- Free craft is still AdmCreative.IsFreeCraft only. VPS untouched.
