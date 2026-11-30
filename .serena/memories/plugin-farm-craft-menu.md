# FarmCraftMenu 0.2.0 (2026-11-30)

Native-style CUI craft menu mirroring vanilla catalog from `ItemManager.bpList` (userCraftable, not hidden).

## Usage
- Chat: `/craft` (alias `/craftmenu`), `/craft search <text>`
- Perm: `farmcraftmenu.use` (admins always); bypass Q block: `farmcraftmenu.bypass`
- Console cmds: farmcraftmenu.close/cat/select/craft/qty (sub|add|max|set N)/fav/search/cancel/skin
- Config: GridColumns(5), MaxCraftAmount(99), SearchResultLimit(150), UseUkrainianNames(true), BlockVanillaUserCraft(false), MaxQueueSeconds(600)

## UI layout (v0.2 redesign)
- Fixed reference-pixel rects (canvas 1280x720), main block anchored at screen center: OffsetMin -563 -244, OffsetMax 563 310 (1126x554). Helper `TL(x,y,w,h)` = top-left based.
- Fullscreen backdrop with blur `assets/content/ui/uibackgroundblur-ingamemenu.mat` + one frame panel (8px padding) => left+right are one block.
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

## Other
- Server craft queue: ingredients taken upfront, cancel = proportional refund.
- WB via `currentCraftLevel`; BP via `blueprints.HasUnlocked`.
- Item icons: `CuiImageComponent.ItemId` + `SkinId` (no ImageLibrary).
- Rust client install found at `D:\All program\Steam\steamapps\common\Rust` (client log output_log.txt there).

## Pending
- In-game visual check of v0.2 by user (sprites, scroll, proportions).
- Saltpeter custom recipes in menu (FarmSaltpeter).
