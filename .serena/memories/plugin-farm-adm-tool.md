# AdmTool + AdmPanel

## Version
AdmTool **1.8.1** (2026-12-03)

## Session perms bug (fixed)
After Carbon hot-reload/vps-update, `GrantAdminSessionPerms` logged **43/128** because `PermissionExists` skipped FOSS perms still compiling. Vanish/Remover then said NoPerms despite session ON.

### Fix
- Always `c.grant` (no skip on !PermissionExists)
- Retry grant at +1s/+3s after session ON
- `OnPluginLoaded` re-grants for active sessions when Vanish/Remover/Radar/TP/… load
- Gated chat/console (`/remove`, `/vanish`, …) allowed when **session is active**, not only via panel token

## UX
- `/admin` panel + `/at on|off`
- Without session: gate message to enable session in `/admin`

## Owner
Steam `76561198614871048` — never leave `vanish.permanent` / `adminradar.auto` granted.