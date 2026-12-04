# init

Проєкт: **rustkibitka** — dedicated Rust + Carbon на спільному VPS.

Перевір [rust-server-stack.mdc](../rules/rust-server-stack.mdc) і [vps-cohabitation-safety.mdc](../rules/vps-cohabitation-safety.mdc).

Не питати Prisma / Next.js / Telegram для цього репо, якщо задача — лише ігровий сервер.

## Перший запуск агента

1. Serena: `activate_project` → `D:\Project\myprog\rustkibitka`
2. PostgresOps: `healthcheck_stack` (read-only)
3. За потреби — SSH snapshot (`free`, `df`, `docker ps`) **без змін** на сервері

## Що ще узгодити з користувачем

- Hostname сервера, `maxplayers`, `worldsize`, опис (UA/EN)
- Чи відкривати порти Rust у firewall панелі провайдера одразу

Docs MCP: `/ctx7` `/rust-docs` `/rust-mcp` — див. `docs/mcp-rust-context7.md`.

Команда: **/init**