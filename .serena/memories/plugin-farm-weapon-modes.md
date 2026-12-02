# Weapons split (2026-12-01)

Former `FarmWeaponModes` → two plugins:
- `plugins/weapons/FarmUziAuto.cs` — Uzi unfolded full-auto (`/wuzi` debug). M16 forced off in config.
- `plugins/weapons/FarmM16Modes.cs` — M16 Burst↔Auto + LR FX (`/wmodes`, `/fm`). Uzi forced off.

Both still Call `FarmAdmTool.IsAdmToolActive` for infinite ammo.
Organizer manifest `weapons`: FarmUziAuto.cs, FarmM16Modes.cs.
