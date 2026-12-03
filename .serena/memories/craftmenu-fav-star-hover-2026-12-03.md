# CraftMenu 0.4.12 — grid fav stars like vanilla (2026-12-03)

- Every grid cell gets top-left star **button** (`FCM.Star.<itemId>`).
- Not favorited: `NormalColor` alpha 0, `HighlightedColor` white on hover.
- Favorited: yellow `ColStar` always; hover slightly brighter.
- `craftmenu.fav <id>` toggles; star redrawn in place (or full grid if in Улюблене category).
- Star drawn **last** on cell (above veil/selection) so clicks work.
- Header УЛЮБЛЕНЕ button kept.
VPS: 0.4.12 loaded OK.