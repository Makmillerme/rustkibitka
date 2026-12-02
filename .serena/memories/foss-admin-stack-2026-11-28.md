# FOSS admin stack

## Installed (vendored in plugins/)
Vanish, RemoverTool, AdminRadar, NTeleportation, InventoryViewer, EntityOwner, Finder, PlayerAdministration.

## Gate (2026-12-01)
All FOSS admin tools are usable only after **FarmAdmTool `/at on`**. Without it: normal player + auth. FarmAdmTool revokes tool perms and clears Vanish/AdminRadar overlays on connect/off.

## Farm side
FarmAdmTool **1.6.0** — session gate for god+FOSS.

## TP
`/tp <player>` = admin TO player — requires `/at on`. Player `/tpr`/`/home` stay.

## Docs
`docs/admin-commands.md`, in-game `/admin help`.