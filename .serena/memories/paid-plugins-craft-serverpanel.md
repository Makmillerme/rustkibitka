# Paid plugins stack (2026-11-28)

## Craft Menu (Codefling, ~$18)
- Purpose: page→book recipe at workbench UI.
- License file: `third_party/paid/CraftMenu.cs` (gitignored) → `deploy/install-paid-plugins.ps1`.
- Docs: `docs/paid-plugins/craft-menu.md`, recipe notes JSON.
- Perm: `craftmenu.use` on default.
- Keep FarmBlueprintFlux `/bpup` + AutoCombine; never enable RegisterServerCraftRecipes.
- PagesPerBook sync: default 10.

## ServerPanel (Mevent, ~$32)
- Docs: `docs/paid-plugins/server-panel.md`, UA copy `hazyava-menu-ua.md`.
- Install same paid drop folder.
- ImageLibrary: free, installed locally via script `-ImageLibrary` (runtime only).

## Local-only
LocalAmmo / LocalGod — local-dev; do not treat as VPS features. FarmAdmTool optional refs.
