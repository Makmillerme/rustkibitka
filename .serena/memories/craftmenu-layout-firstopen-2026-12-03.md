# CraftMenu grid first-open shift

## Cause
`inventory.togglecrafting` is client-only. Menu parents to Crafting. ScrollView ContentTransform paints wrong if mounted before Crafting exists. Click → DrawGrid → snaps.

0.4.37 ScheduleGridRelayout from OpenUi/ArmPlayer was **too early** (no Crafting yet) — local Q showed no fix.

## Fix 0.4.38 (local)
- ContentTransform: top-left fixed width + VNP=1 (Oxide docs).
- On **enter look-freeze** → full `OpenUi(scheduleRelayout: true)` (Crafting live with Q).
- On leave freeze → pre-arm OpenUi without early relayout.
- `/craft` delayed OpenUi still passes scheduleRelayout.
- OnPlayerInput backup (FIRE/USE/JUMP/RELOAD) → ScheduleGridRelayout.
- Debounce `_gridRelayoutBusy` 0.7s.

## Test
Walk (or look around) then press Q — grid should snap within ~0.5s. Standing AFK then Q may still need a nudge look or `/craft`.
