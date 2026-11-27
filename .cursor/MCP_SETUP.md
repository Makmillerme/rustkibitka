# MCP для `rustkibitka`

## Проєкт

- **Репо:** `d:\Project\myprog\rustkibitka` — конфіги, деплой, плагіни Carbon для Rust
- **VPS:** [Хостинг Україна](https://www.ukraine.com.ua), `173.242.62.135` (сайт + бот + Postgres уже на цій машині)
- **Правило безпеки:** [vps-cohabitation-safety.mdc](rules/vps-cohabitation-safety.mdc)

## Serena (`user-serena`)

```
activate_project {"project": "D:\\Project\\myprog\\rustkibitka"}
```

Після суттєвих кроків — `write_memory` (стан VPS, рішення по Rust).

## Інші MCP

| Сервер | Коли |
|--------|------|
| **user-postgres-ops** | Health/read-only SQL на Postgres; **не** дропати БД на прод |
| **user-sequential-thinking** | `/plan`, складний деплой або моди |
| user-shadcn, shadcnspace, next-devtools | Лише якщо явно не стосуються Rust — за замовчуванням **не використовувати** |
| user-github | За запитом |

Конфіг: `.cursor/mcp.json` (локально може бути мінімальний) + глобальний `~/.cursor/mcp.json` (тут зазвичай postgres-ops, serena, sequential-thinking).

Якщо `user-postgres-ops` показує помилку discovery — виконай `mcp_auth` для цього namespace, потім `healthcheck_stack`.

## Команди (успадковані)

Актуальні для цього репо: `/plan` `/serena` `/PostgresOps` `/docs`  
Не актуальні без запиту: `/ui-add` `/phone-dev` `/bot-init` `/uk-layout` (MTruck).

## SSH

MCP postgres-ops уже ходить на `root@173.242.62.135` для health/scripts. Додатковий огляд VPS — SSH read-only з локальної машини (ключ користувача).