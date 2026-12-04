# Deploy workflow (local-first)

## Rule (alwaysApply)
`.cursor/rules/local-first-then-vps.mdc` — фічі/фікси **спочатку** на `server/runtime`; VPS лише після локальної перевірки або явного «викладай на VPS».

## Paths
- Local: `server/runtime/` + `deploy/local-*.ps1`
- Live: `/opt/rustkibitka`
- Git clone: `/opt/rustkibitka-src`
- Script: `deploy/vps-update.sh` (organizer `cmp -s` — лише змінені файли)

## Exceptions
- Protocol mismatch / Steam update on the host that rejects clients
- Read-only VPS diagnostics
