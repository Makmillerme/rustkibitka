# MiniMapRound 1.2.0: new ring, no blink, marks (2026-12-02)

## Ring art
- Source art at repo root `Іржава мінімапа з чотирма кнопками.png` (1168x1347, untracked, not committed). Resized x0.6 with HighQualityBicubic to `plugins/hud/data/MiniMapRound/ring.png` 701x808 (391 KB).
- Measured (texture px): hole D 550, centre (344.7, 347.7); four slot centres x = 223.2 + 83.7*i, y = 714.6; slot hit 68. Constants HoleD/HoleX/HoleY/SlotX0/SlotStep/SlotY/SlotHit/RingW/RingH at the top of MiniMapRound.cs.
- `Unit() = (Size - Overlap) / HoleD`, Overlap 4 so the ring edge covers the window rim. Ring left = Left()+Size/2-HoleX*Unit, top = -Margin-Size/2+HoleY*Unit.
- Slots: 0 `+` (roundmap.zoomin), 1 `-` (roundmap.zoomout), 2 `M` names toggle, 3 grid text (bold `robotocondensed-bold.ttf`, size Size*0.058, outline, rect widened by 6 px, not a button). Buttons are CuiButtonComponent elements with transparent colour, no text. `RoundDim` is a mask.png disc over slot 2, always present, colour updated (alpha 0 or 0.66) when names are off.
- Local runtime config Margin set to 24 (rim sticks out ~14 px).

## No blink
- Map element is only ever Updated (rect transform) on zoom change; Aim() = Follow + Token update + Dim update + Seed + SyncSpots.
- Map has two child layers (full-size transparent panels): `RoundSpots` (monument names, destroyed/added only when WantSpots changes) and `RoundMarks`. Marks layer must stay above spots, so SyncSpots rebuilds the marks layer in the same batch when spots return.

## Marks
- Probed API: `ProtoBuf.PlayerState` (Rust.Data.dll) has `pointsOfInterest`, `deathMarker`, `pings` (List<MapNote>; MapNote: worldPosition, colourIndex, label, icon, timeRemaining). `BasePlayer.State`, `currentTeam`, `RelationshipManager.ServerInstance.FindTeam(id).members`. `MapMarker.serverMapMarkers` with `appType` (ProtoBuf.AppMarkerType: CargoShip, CH47, PatrolHelicopter, Crate, TravellingVendor...).
- Poll `RefreshMarks` every `Marks refresh seconds` (0.5): CollectWorld once per tick, Personal per player, DiffMarks keeps `_marks[id]` key -> `at@style`; moved = Update rect, new = add group (dark bead + colour bead from mask.png + bold label), gone/changed = DestroyUi.
- Config: Show map notes, Show team members, Show world events, Marks refresh seconds. Chat `/roundmap marks`, console `roundmap.marks` per-player toggle.

## Deploy / check
- organizer copies ring.png; compile OK as v1.2.0, no runtime exceptions in console.tail (one player online). Visual check by the user pending.
- VPS not touched.
