# FarmCraftMenu 0.3.0 (2026-12-01)

Native-style CUI craft menu mirroring vanilla catalog from `ItemManager.bpList` (userCraftable, not hidden).

## Usage
- Chat: `/craft` (alias `/craftmenu`), `/craft search <text>`
- Perm: `farmcraftmenu.use` (admins always); bypass Q block: `farmcraftmenu.bypass`
- Console cmds: farmcraftmenu.close/cat/select/craft/qty (sub|add|max|set N)/fav/search/searchclear/cancel/skin
- Config: GridColumns(5), MaxCraftAmount(99), SearchResultLimit(150), UseUkrainianNames(true), BlockVanillaUserCraft(false), MaxQueueSeconds(600)

## UI layout (v0.2 redesign)
- Fixed reference-pixel rects (canvas 1280x720), main block anchored at screen center: OffsetMin -563 -244, OffsetMax 563 310 (1126x554). Helper `TL(x,y,w,h)` = top-left based.
- Fullscreen backdrop with blur `assets/content/ui/uibackgroundblur-ingamemenu.mat` + one frame panel (8px padding) => left+right are one block.
- Glass colors v0.2.1 (after commit 9d2310a, not yet committed): user said v0.2 washed out vs native. Backdrop `0.02 0.02 0.02 0.72`, frame `0.07/0.84`, sections `0.12 0.12 0.11 0.84`, cells `0.2/0.72`, rows `0.16/0.58`, buttons `0.22/0.78`. v0.2.0 values stay in that commit.
- Left: categories (sprite icon + UA title + count, blue selected) x0 w140; grid ScrollView (`CuiScrollViewComponent`, vertical, square cells) x144 w418 h440; search bar under grid; queue strip bottom (watermark "ЧЕРГА ВИГОТОВЛЕННЯ", tiles with time/amount/progress, click = cancel).
- Right (x568 w558): header (icon, title, fav, close, time box, +amount, workbench, description, ІНФОРМАЦІЯ box), SKINS horizontal ScrollView (default + owned skins), ingredients table (КІЛЬКІСТЬ / ТИП ПРЕДМЕТУ / ВСЬОГО / Є), controls (- input + max, МАКС, СТВОРИТИ).
- Partial redraws: separate roots FCM.Cats / FCM.Grid / FCM.Search / FCM.Queue / FCM.Detail. Select only moves `FCM.Sel` overlay + redraws Detail (grid scroll kept). Fav toggles star element `FCM.Star.<id>`. Queue tick redraws only queue when signature (count/item/ceil sec) changes.
- Category sprites from `assets/icons/*` (star, inventory, construction, home, resource, clothing, tools, medical, weapon, ammunition, traps, electric, fork_and_spoon, joystick, gear, menu_dots). Server has no client UI assets, so FileSystem.Load can't verify sprites; list taken from public CUI sprite lists.

## Skins
- `ItemDefinition.skins` (Skin.id/itemid/name) + `ItemDefinition.FindSkin(itemid, skin.id)`; `def.skins2` (IPlayerItemDefinition DefinitionId/WorkshopId/Name).
- Ownership: `player.blueprints.CheckSkinOwnership(int, BasePlayer)` (2nd arg is BasePlayer, NOT ulong).
- Craft job stores SkinId; output via `ItemManager.CreateByItemID(id, amount, skin)`.

## UA localization
- `server/data/FarmCraftMenu_uk.json` -> copy to `carbon/data/`. Format `{shortname: [name_uk, desc_uk]}`, 1307 entries.
- Source: github.com/LehaSex/rust-game-icons `items.json` + `items.desc.json` (synced from game localization, 31 langs). Regenerate when new items appear.
- Search matches UA name, English name and shortname.
- Custom crafts: `RefreshCustomRecipes` pulls `API_Recipes` from FarmSaltpeter and FarmAntiradSyringe. Селітра is an extra resources entry. Порох replaces the vanilla gunpowder card and takes saltpeter by skin. Антирадіаційний шприц is an extra medical entry (skin 3849050205) and does not replace the vanilla syringe. `create: saltpeter` still maps to FarmSaltpeter.API_Create. Any other create value except `item` is the plugin name. StrictSkin ingredients count and take only that skin, including skin 0, so an antirad syringe is not spent as a plain syringe. Saltpeter ingredients are not StrictSkin, so their old counting is unchanged. Loaded local check: Custom crafts: 3.
- Item stats: the Information box lists real characteristics for attire, weapon, food, medical, and electrical. Items without those stats do not get an Information box at all (no blueprint sentence). Custom recipes use the same box only when CollectInfoStats or ExtraStats has lines.
- Catalog v0.2.8 keeps userCraftable items that are on the default client: skips hidden, isRedirectOf, NeedsSteamItem, NeedsSteamDLC, steamItem, and steamDlc. Local reload: 434 blueprints, 234 skipped. Custom crafts are separate and stay (saltpeter, gunpowder, antirad syringe).
- Panel redraws use CommitPanel: AddUi first, then DestroyUi of the previous generation name, so select/craft/category no longer flash an empty frame. Select and custom select only move FCM.Sel and redraw Detail; the grid stays.
- Top tabs above the main block (FCM.Tabs): ВИГОТОВИТИ (active, assets/icons/exit.png) and ІНВЕНТАР (assets/icons/enter.png). Inventory tab closes /craft and runs inventory.toggle. Custom inventory comes later.
- OnPlayerDeath and disconnect call CloseUi so the blur/cursor cannot stick after respawn.
- Custom recipe icons are ItemId+SkinId again. FileStorage PNG path removed.
- Weapon attachments: CollectInfoStats reads ProjectileWeaponMod on any category (burst module is Component). Percent = (scalar-1)*100 + offset*100. Fire rate inverted.

## Other
- Server craft queue: ingredients taken upfront, cancel = proportional refund.
- Workbench v0.2.2: `currentCraftLevel` (after `InvalidateWorkbenchCache`) plus a physical scan. Vanilla getter walks `player.triggers` for `TriggerWorkbench` and rejects the bench unless `IsVisible(eyes, Infinity)`, so it often returns 0 while the player stands in the craft zone. Scan: `Vis.Entities` radius 4.5, accept if feet/chest is inside `WorkbenchTrigger` collider (0.3m slack) or within 3.2m of the bench. Highest `Workbenchlevel` wins. While the menu is open, a 0.5s timer redraws Detail when the level changes (`_benchTimers`).
- Search v0.2.2: `farmcraftmenu.search` updates only the grid, never rebuilds the input (rebuild dropped focus after the first character). Placeholder `FCM.Search.Ph`. Clear button is `farmcraftmenu.searchclear`, which does rebuild the field.
- BP via `blueprints.HasUnlocked`.
- Item icons: `CuiImageComponent.ItemId` + `SkinId` (no ImageLibrary).
- Rust client install found at `D:\All program\Steam\steamapps\common\Rust` (client log output_log.txt there).

## Pending
- In-game visual check of v0.2 by user (sprites, scroll, proportions).
- Saltpeter custom recipes in menu (FarmSaltpeter).
