# MiniMapRound 1.3.0: close button on the ring and open button (2026-12-02)

- New ring art `Іржава мінімапа з чотирма кнопками.png` (1168x1346, now with a small red close well on the rim at top right). Resized x0.6 to ring.png 701x808. Re-measured: HoleD 548, hole centre (345, 347.4), slots x = 222.4 + 84*i, y 714.6, close well centre (576.1, 102.6), hit 46 (all texture px, constants at the top of MiniMapRound.cs).
- Open button art `Кругла кнопка мінікарти з компасом.png` (1254x1254, transparent): cropped square (54,61,1130,1130) and resized to `data/MiniMapRound/open.png` 256x256.
- Close well = transparent CuiButton `RoundClose` -> `roundmap.hide`. Open = element `RoundOpen` (RawImage open.png, top right, edge = max(6, Margin-8), size config `Open button size`, default 30 after the user found 46 too big) with a child transparent button -> `roundmap.open`. Shown only while hidden; Show() draws it for hidden players, destroys it when the map comes back, Unload destroys it.
- Hidden state persists in `data/MiniMapRound_hidden.json` (Interface.Oxide.DataFileSystem, List<ulong>); disconnect no longer clears it. Hide/Reveal helpers, `/roundmap` toggles them.
- Compile OK as v1.3.0. Visual check by the user pending. VPS untouched.
