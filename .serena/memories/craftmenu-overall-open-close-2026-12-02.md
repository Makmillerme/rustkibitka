# CraftMenu 0.4.0: Overall open/close without text shield (2026-12-02)

User rejected the FCM.Shield text cover ("ВАНІЛЬНИЙ КРАФТ ВИМКНЕНО").

Desired UX: our menu opens over the native craft screen → native closes → our menu stays and can open/close.

Implementation:
- Menu always on CUI layer Overall (above native) with blur + cursor.
- OpenOurMenu(closeNative): OpenUi then optionally inventory.togglecrafting + EndLooting (debounced 0.8s). closeNative=true only from Crafting-layer click, OnClientCommand, CanCraft/OnItemCraft.
- CloseOurMenu: DestroyUi only + reinstall invisible Crafting trigger. Does NOT togglecrafting (would reopen vanilla).
- Toggle via Q bind → craftmenu.toggle, /craft, side КРАФТ button.
- FCM.Shield is now a fully transparent fullscreen button on Crafting (no text). One click → OpenOurMenu(closeNative:true).
- CanCraft still returns false for everyone except craftmenu.bypass.
- Free craft remains AdmCreative-only.

VPS untouched.
