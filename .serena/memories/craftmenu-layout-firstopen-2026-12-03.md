# CraftMenu grid first-open shift

## Symptom
Item grid cells shifted left (into cats) with empty space on the right until any click; click redraws via DrawGrid and snaps.

## Cause (docs + observed)
Rust `CuiScrollViewComponent` ContentTransform can lay out wrong on first paint when parent is Crafting layer (parent rect not ready). Stretch content anchors (`0 1`–`1 1`) amplify horizontal shift. Click → command → DrawGrid again → correct.

Oxide docs ScrollView: top-anchored ContentTransform, `Pivot`, `VerticalNormalizedPosition = 1`.

## Fix 0.4.37
- ContentTransform: `AnchorMin/Max = 0 1`, `Pivot = 0 1`, fixed `OffsetMax = viewW`, not full-width stretch.
- `VerticalNormalizedPosition = 1f`, `HorizontalNormalizedPosition = 0f`.
- Scroll viewport RectTransform with `Pivot = 0.5 1`.
- `ScheduleGridRelayout` after every `OpenUi` at 0.08s and 0.22s (force `GridSig = null` + `DrawGrid`).
