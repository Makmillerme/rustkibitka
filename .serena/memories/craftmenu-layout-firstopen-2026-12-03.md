# CraftMenu layout / selection sync (2026-12-03)

## 0.4.23
- `LeftShift = 0`, delayed OpenUi after `togglecrafting`.

## 0.4.24
- SyncSelectionToVisible on cat/search; PreferUsefulCategory; first-open rebuild; FramePadLeft 18.

## 0.4.25
- **Grid top-align:** `contentH = Max(viewH, needed)` знову. Без `>= viewH` клієнтський ScrollRect **центрує** короткий content — картки «по середині» замість зверху. Порожній низ панелі при малій кількості BP — норма (фіксована GridH), не скрол-пустота.

VPS: Loaded CraftMenu v0.4.25.
