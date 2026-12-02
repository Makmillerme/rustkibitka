# 2026-12-02 MiniMapRound refresh rate
- User asked about FPS and wanted to test 60. CUI has no fps, only how often the server sends an update. Before: map and dot were destroyed and re-added (flicker, big messages), timer min 0.5 s.
- Now: Mark() sends CuiElement { Name, Update = true } with only the changed components: Map rect transform (Follow update=true), Dot raw image (arrow sector) + rect (Token update=true), grid text (GridAt update=true). Full rebuild only on show and zoom change (Aim uses Follow(..., false)). Names are children of Map, so they move with it without being re-sent.
- Refresh seconds default 0.1, min 0.016. Local config server/runtime/carbon/configs/MiniMapRound.json was set to 0.016 (about 60 Hz) for a test; revert to 0.1 or 0.05 for real servers.
- Nothing is sent when the player stands still (PinKey / ViewKey / grid unchanged).
- Not measured with a client; tick rate and network limits apply. VPS untouched.
