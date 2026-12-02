# Plugin taxonomy (2026-12-01) — no Farm prefix

First-party plugins renamed: stripped `Farm` from filenames/classes/Info/perms.
Examples: `AdmTool`, `HazyavaBottle`, `CraftMenu`, `UziAuto`, `M16Modes`.
Author Info: Hazyava.
Perms: `craftmenu.use`, `bowrockets.use`, `hazyavabottle.admin`, …

Organizer: `plugins/organizer/manifest.json` + `deploy/plugin-organizer.ps1|.sh`.
Rename helper: `deploy/strip-farm-prefix.py` (already applied).
