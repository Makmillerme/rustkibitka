# Local admin

- SteamID64: 76561198614871048 (po_p1suriky / Makmiller)
- `users.cfg` ownerid set
- Carbon: `c.grant user 76561198614871048 *` (2026-11-29) + group `admin`
- After `*`, revoke autos: `c.revoke user 76561198614871048 vanish.permanent` and `c.revoke user 76561198614871048 adminradar.auto` (done 2026-12-01). Otherwise Vanish permanent + ESP start on every login.
- Without Carbon grants, PlayerAdministration / Vanish / Remover / Radar UI look "missing" even if plugins are loaded
- FarmAdmTool was unloaded at boot (ClientRPCPlayer compile) — fixed 1.4.6; `/admtool` `/at` available after load
