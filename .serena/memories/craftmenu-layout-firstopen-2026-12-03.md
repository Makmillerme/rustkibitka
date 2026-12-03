# CraftMenu layout / selection sync (2026-12-03)

## 0.4.23
- `LeftShift = 0`, delayed OpenUi after `togglecrafting`, `contentH` without `Max(viewH)`.

## 0.4.24 (після скріна гравця: Resources + detail Metal Shop Front)
- **CmdCat / search**: `SyncSelectionToVisible` + `DrawDetail` — detail більше не лишається з іншої категорії.
- **OpenUi**: `PreferUsefulCategory` (порожні Favorites → перша непорожня) + sync selection.
- First-open: mount @0.14s; one rebuild @0.32s per session (`_craftLayoutPass`).
- Frame pad left **18** (без LeftShift) — native strip під кришкою, cats не кліпаються.

VPS: Loaded CraftMenu v0.4.24.

Повʼязано: `mem:craftmenu-fav-star-hover-2026-12-03`, `mem:stacks-smelted-components-2026-12-03`