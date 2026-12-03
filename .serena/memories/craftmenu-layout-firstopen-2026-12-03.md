# CraftMenu 0.4.23 — first-open layout (non-admin)

**Дата:** 2026-12-03

## Проблема
У звичайних гравців при першому відкритті craft UI ламався layout (категорії/сітка), адмінам часто ок — не окремий UI, а race + LeftShift + contentH.

## Фікс (plugins/menus/CraftMenu.cs v0.4.23)
- `LeftShift = 0f` (раніше зсув кліпав ліву колонку)
- `ShowCraftScreen`: `togglecrafting` → `ScheduleOpenUi` 0.06s + 0.18s (другий pass після стабілізації Crafting layer)
- `ToggleCraftScreen`: якщо вже відкрито — `CloseUi`
- Scroll `contentH`: без `Max(viewH)` — не роздувати порожній scroll для малої кількості BP

## VPS
Задеплоєно `/opt/rustkibitka/carbon/plugins/CraftMenu.cs` — Loaded CraftMenu v0.4.23, catalog base=434 dlcPool=41.

## Повʼязано
- `mem:craftmenu-diag-dlc-2026-12-03`
- `mem:craftmenu-fav-star-hover-2026-12-03`