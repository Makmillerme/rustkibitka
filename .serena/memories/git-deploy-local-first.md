# Deploy workflow (local-first)

## Rule
Develop on PC → `git commit` / `git push` → VPS `bash /opt/rustkibitka-src/deploy/vps-update.sh`.
**Do not** SCP plugins to `/opt/rustkibitka/carbon/plugins` in the normal Agent flow.

## Paths
- Live runtime: `/opt/rustkibitka`
- Git clone: `/opt/rustkibitka-src` (one-time deploy key to GitHub `Makmillerme/rustkibitka`)
- Script: [`deploy/vps-update.sh`](deploy/vps-update.sh)
- Unit: [`deploy/rustkibitka.service`](deploy/rustkibitka.service) (= `systemd/rustkibitka.service`)
- UK lang: `deploy/lang/uk/` → synced to `carbon/lang/uk/`

## FOSS in repo
Vanish, RemoverTool, AdminRadar, NTeleportation, InventoryViewer, EntityOwner, Finder, PlayerAdministration (patched) live under `plugins/` next to Farm*.

## Scratch
`.deploy-staging/` is gitignored.
