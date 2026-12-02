# 2026-12-02 MiniMapRound crash on join
- Bug: the first vanilla-render version stored a 5.4 MB PNG in FileStorage. The client got "InvalidOperationException: Attempted to read past the end of the BufferStream" and was disconnected right after "joined" (server log: "disconnecting: Attempted to read past the end of the BufferStream"). A stored file is sent as one network message, so big files break the join.
- Fix: MapImageRenderer.Render(..., lossy=true) gives a JPEG (647 KB at 2048 px), stored with FileStorage.Type.png like ImageLibrary does. RenderVanilla loops: if bytes > "Max map image size KB" (default 1200, clamp 200..3000) resolution *= 0.75 and re-render, up to 6 times, else falls back to the small terrain-shader map.
- Rule of thumb: keep any FileStorage/CUI image well under ~1.5 MB.
- Needs a client check: map shows and join works. VPS untouched.
