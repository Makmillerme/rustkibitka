# CraftMenu 0.3.6: show on the Crafting layer (2026-12-02)

Remote `bind` / `input.bind` from the server is ignored by the Rust client (Facepunch blocked it years ago; uMod Craft UI thread). Q stays `inventory.togglecrafting` and opens the client crafting screen. That screen cannot be closed from the server.

Fix: menu root parent is CUI layer `Crafting` (config UiLayer). It exists only while the crafting view is open, fullscreen opaque, so it covers the vanilla craft panel. Installed on connect, sleep end, and when OnClientCommand sees inventory.togglecrafting. /craft and craftmenu.toggle also send inventory.togglecrafting. Close button toggles that view and leaves the UI in place. BindCraftKey default false so we do not steal Q. CanCraft still returns false (vanilla queue blocked). Free craft remains AdmCreative-only.

NeedsCursor removed on this layer so the cursor is not forced in the world. VPS untouched.
