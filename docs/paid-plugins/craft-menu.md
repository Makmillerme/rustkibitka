# Craft Menu (Hazyava)

**Мета:** recipe **N× Blueprint Page → 1× Blueprint Book** біля верстака. Vanilla craft UI **не** показує server recipes — `FarmBlueprintFlux.RegisterServerCraftRecipes` лишається `false`.

**Backup:** `/bpup` + `AutoCombinePages` у `FarmBlueprintFlux`.

## Встановлення

1. Купити [Craft Menu](https://codefling.com/plugins/craft-menu).
2. Скопіювати `CraftMenu.cs` → `third_party/paid/CraftMenu.cs`.
3. `powershell -File deploy/install-paid-plugins.ps1` (копіює в `server/runtime/carbon/plugins/`).
4. Permission:
   ```
   c.grant group default craftmenu.use
   ```
5. Рецепт (web editor): [tools.rustplugins.net/craftmenu](https://tools.rustplugins.net/craftmenu)
   - Item shortname: `blueprintbook`
   - Display: `Blueprint Book` (або UA назва в lang)
   - Category: Resources / Components
   - Workbench tier: **1** (доступно з T1+)
   - Research cost: `0` (за замовчуванням unlocked) **або** scrap за балансом
   - Ingredients: `blueprintpage` × **PagesPerBook** (зараз у FarmBlueprintFlux default = **10**)
   - Craft time: `5`–`15` с
6. Імпорт: `/craftmenu config <share-code>` або ручний JSON після першого запуску.

## Синхрон з FarmBlueprintFlux

| Параметр | Значення |
|----------|----------|
| PagesPerBook | Має збігатися з Craft Menu ingredient amount |
| `/bpup` | Залишаємо завжди |
| RegisterServerCraftRecipes | `false` |

## Validation

- Біля WB видно recipe book.
- `/bpup` з 10 page → 1 book.
- Без `craftmenu.use` — vanilla WB без кастом-меню.
