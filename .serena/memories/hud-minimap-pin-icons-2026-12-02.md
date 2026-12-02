# MiniMapRound 1.4.0: map note stickers and death sign (2026-12-02)

- User supplied five pin stickers (285x363, transparent, tip at bottom centre) and a skull sign (1122x1402). Masters renamed and moved to `plugins/hud/art/MiniMapRound/`: `pin1_yellow`, `pin2_blue`, `pin3_green`, `pin4_red`, `pin5_purple`, `death_marker`.
- Runtime assets in `data/MiniMapRound/`: `pin1_yellow.png`..`pin5_purple.png` 72x92, `death.png` 68x110 (cropped to opaque bounds x 214..902, y 138..1259 of the master).
- Order = in-game colour number 1..5: yellow, blue, green, red, purple. Code maps `note.colourIndex % 5` -> `pin<N>` (assumed 0-based; if the colours come out shifted by one, change the index in Personal()).
- MarkSpec got Icon/IconW/IconH. AddMark draws the sticker with its bottom centre on the point (child of the group, offset min `-w/2 0`, max `w/2 h`), label sits above it; dot beads remain as fallback and for pings, team and world events. Style key includes icon and height so a change redraws the mark.
- Config: `Map note icon height` 16, `Death marker icon height` 22. Death sign has no text label.
- Compile OK as v1.4.0, deployed locally. Visual check by the user pending. VPS untouched.
