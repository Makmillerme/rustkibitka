# MCP для `rustkibitka`

## Проєкт

- **Репо:** `d:\Project\myprog\rustkibitka` — Carbon-плагіни, деплой, конфіги Rust
- **VPS:** Хостинг Україна `173.242.62.135` (сайт + бот + Postgres уже там)
- **Безпека:** [vps-cohabitation-safety.mdc](rules/vps-cohabitation-safety.mdc)
- **Docs MCP:** [docs/mcp-rust-context7.md](../docs/mcp-rust-context7.md)

## Serena (`user-serena`)

```
activate_project {"project": "D:\\Project\\myprog\\rustkibitka"}
```

Після суттєвих кроків — `write_memory`.

## Docs MCP (обовʼязково для API)

| Сервер | Коли |
|--------|------|
| **context7** | Docs зовнішніх бібліотек (`/ctx7`) — OAuth у Cursor MCP |
| **rust-oxide-dev** | Oxide/Carbon hooks, guides (`/rust-docs`) — клон `d:\Project\myprog\mcp_rust_game_dev` |

Не вигадувати сигнатури hooks з памʼяті моделі — спочатку MCP docs.

## Інші MCP

| Сервер | Коли |
|--------|------|
| **user-postgres-ops** | Health / read-only SQL; **не** дропати прод БД |
| **user-sequential-thinking** | `/plan`, складний деплой або моди |
| user-github | За запитом |
| shadcn / next-devtools | **Не** для цього репо |

## Команди

Актуальні: `/plan` `/serena` `/init` `/uk-layout` `/ctx7` `/rust-docs` `/rust-mcp`  
Не актуальні тут: `/ui-add` `/phone-dev` `/bot-init`
