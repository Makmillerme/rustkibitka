# CraftMenu 0.4.22 — blink fix + DLC catalog (2026-12-03)

## Blink root cause
`ReArmClosedMenus` (every 0.5s) called `OpenUi` on wasStill→!still **without** `!IsOpen` → full DestroyUi+rebuild while menu already open → flicker.

**Fix:** `if (wasStill && !still && !IsOpen(player)) OpenUi(player)`.

## Bench hysteresis
`EnsureBenchWatch`: require **2 identical** workbench level samples before `DrawDetail` (stops 0↔N edge flicker).

## DLC catalog
- `_allBps` base (unchanged filter).
- `_dlcBps` / `_dlcByCategory` / `_dlcItemIds`: `IsSteamDlcCraft` — not redirect, not steamItem, has `steamDlc` (no bypass) or `NeedsSteamDLC`.
- `OwnsDlcFor`: `steamDlc.HasLicense(player)` then `PlatformService.PlayerOwnsDownloadableContent((ulong)userID, dlcAppID)`.
- `GetCategoryList` / search / counts merge owned DLC; `TryEnqueueCraft` re-checks license.
- VPS load: `base=434, dlcPool=41, skippedStoreOrRedirect=193`.

## Diag
`craftmenu.diag` — admin or `craftmenu.diag` perm. Prints open/cat/visible/wb/dlc pools.

Still skip pure steamItem + isRedirectOf.