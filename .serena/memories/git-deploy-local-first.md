# Deploy workflow (local-first)

## Rule
Develop on PC → `git commit` / `git push` → VPS `bash /opt/rustkibitka-src/deploy/vps-update.sh`.
**Do not** SCP plugins to `/opt/rustkibitka/carbon/plugins` in the normal Agent flow.

## Why ALL plugins used to reload
`plugin-organizer.sh` previously `cp -f` every file → new mtime → Carbon recompiles/reloads **all** plugins (RAM spike / OOM risk).
**Fixed 2026-12-03:** organizer `cmp -s` / hash skip — only changed files are copied.

## Paths
- Live: `/opt/rustkibitka`
- Git: `/opt/rustkibitka-src`
- Script: `deploy/vps-update.sh`
