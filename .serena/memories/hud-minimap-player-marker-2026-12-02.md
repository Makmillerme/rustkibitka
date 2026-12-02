# MiniMapRound 1.6.0: new player marker (2026-12-02)

- Master art `plugins/hud/art/MiniMapRound/player_marker.png` (1524x1524, round coin, dark chevron pointing LEFT, transparent corners; moved from the repo root).
- CUI cannot rotate images, so 16 PNGs were generated with System.Drawing (RotateTransform, HighQualityBicubic, PArgb, 72x72): `data/MiniMapRound/marker_00.png` (facing north) .. `marker_15.png`, step 22.5 deg clockwise. Rotation = heading + 90 because the art points west. Verified N/E/S/W on a contact sheet.
- Code: `MarkerFile(i)` loads them; `BuildArrows` uses `MarkerFile(i) ?? ArrowPng(i*22.5f)` so the drawn arrow stays as fallback. Sector logic unchanged (round(eyes yaw/22.5)&15). Config `Player marker size` default 13 in 1.6.1 (was 20, user: still huge, must be smaller than the 16 px pin but not tiny) (10..48), used in Token add and update paths, offsets via F() (culture safe).
- Compile OK as 1.6.0, deployed locally. Visual check by the user pending. VPS untouched.
