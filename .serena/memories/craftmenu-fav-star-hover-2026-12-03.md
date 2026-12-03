# CraftMenu fav / double-click (2026-12-03)

## 0.4.20
- **Double-click craft:** `DoubleClickSeconds` **0.7 → 0.35**; craft only if item already selected AND second click inside window (same for custom recipes).
- **Hover star (safe):** full-cell Hit uses Facepunch ColorBlock + **`assets/icons/star.png`** (Normal α0 / Highlighted α0.45). No FileStorage PNG (that AddUI-NRE'd).
- Corner `AddFavStar` still toggles fav (yellow when on).
- Removed always-on ghost `AddStarReveal`.

Research: Oxide/Facepunch CUI hover = Button `normalColor`/`highlightedColor` tinting the button’s own asset Sprite. Child/PNG atlas tricks are separate and broke clients here.

VPS: 0.4.20.