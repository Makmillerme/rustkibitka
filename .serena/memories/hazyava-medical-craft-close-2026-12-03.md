# Hazyava medical crates + CraftMenu close X (2026-12-03)

## HazyavaBottle 1.2.1
- Added **medical crates** (`crate_normal_2_medical`, `crate_medical`) at **12%**.
- `IsTargetBasicCrate` no longer matches `*_medical` (separate `MedicalChance`).
- Still: `crate_normal_2` 8%, food 15%, fridge 20%×2.
- VPS loaded: `medical=0.12`.

## CraftMenu 0.4.9
- **Bug:** `CmdClose` called `inventory.togglecrafting` then `ScheduleRearm` → menu reopened → X looked broken.
- **Fix:** `CloseUi` + `togglecrafting`, no `ScheduleRearm` (re-arm via `ReArmClosedMenus`).
- Close hitbox slightly larger, named `*.Close`, drawn last in header.

VPS: both plugins hot-loaded OK.