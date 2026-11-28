# MCP для `rustkibitka`

## Проєкт

- **Репо:** `d:\Project\myprog\rustkibitka` — Carbon-плагіни, деплой, конфіги Rust
- **VPS:** Хостинг Україна `173.242.62.135` (сайт + бот + Postgres уже там)
- **Безпека:** [vps-cohabitation-safety.mdc](rules/vps-cohabitation-safety.mdc)

## Serena (`user-serena`)

```
activate_project {"project": "D:\\Project\\myprog\\rustkibitka"}
```

Після суттєвих кроків — `write_memory`.

## Інші MCP

| Сервер | Коли |
|--------|------|
| **user-postgres-ops** | Health / read-only SQL; **не** дропати прод БД |
| **user-sequential-thinking** | `/plan`, складний деплой або моди |
| user-github | За запитом |
| shadcn / next-devtools | **Не** для цього репо |

## Команди

Актуальні: `/plan` `/serena` `/init` `/uk-layout`  
Не актуальні тут: `/ui-add` `/phone-dev` `/bot-init`
