# 2026-12-02 MiniMap Round
- Third-party MiniMapRound 1.0.8 (MixMods). Zip SHA-256 5017f4f0f1b9c203e2ddf6eb8446e6668ee6001f95f1a3f6f0793009747a8f10 matches the listing. Code review: no network, no shell, no admin flags. Reads three PNGs from carbon/data/MiniMapRound, draws a 512px map from terrain, timer.Every for the marker. Line 14 of MiniMapRound.cs has a vendor watermark of U+2060/U+200B/U+200C inside a doc comment only; left intact.
- Repo: plugins/hud/MiniMapRound.cs, plugins/hud/data/MiniMapRound/{mask,ring,player}.png, LICENCE.txt, CHANGELOG.txt, README.md. Manifest category hud.
- Organizer (ps1 and sh) now copies plugins/<category>/data/** to carbon/data/**.
- Local Carbon loaded it: "Loaded plugin MiniMapRound v1.0.8" and "ready, 512 px." Not checked visually in game. Hub button stays hidden without MixCore.
- VPS not touched.
