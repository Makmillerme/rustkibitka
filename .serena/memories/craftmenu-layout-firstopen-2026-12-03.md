# CraftMenu grid layout / blink

## 0.4.39 (stable)
- **Do not** full `OpenUi` on look-freeze enter/leave — that blinked the whole menu on any camera move (0.4.38 regression).
- ReArm back to 0.4.33 style: `OpenUi` only when `wasStill && !still && !IsOpen`.
- Enter freeze + IsOpen: **one-shot** `ScheduleGridRelayout` → single `DrawGrid` at 0.2s (not 4×, not remount).
- Removed `OnPlayerInput` relayout.
- ContentTransform still top-left + VNP=1.
- `/craft` may still pass `scheduleRelayout: true` once after delayed OpenUi.
