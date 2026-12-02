# AdmTool + AdmPanel (2026-12-01)

## Bug fixed
Duplicate old `Farm Adm Tool` + new `Adm Tool` both loaded → `/at on` hit one instance, command gate used another (`IsActive` false). Unloaded Farm* duplicates.

## UX
- `/admin` opens **AdmPanel** CUI (master switch + Vanish/Radar/Remove toggles, padmin, surface, help).
- `/admin help` — chat list with explanations; `/craft` always without at.
- `/at on|off` still toggles master via AdmTool.SetActive (Call from panel).

## Plugins
AdmTool, AdmPanel, AdmCombat, AdmCreative, BowRockets.
