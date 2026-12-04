# Context7 + Rust Oxide MCP (rustkibitka)

Мета: агент **читає актуальні docs** (hooks, API, libs), а не вигадує сигнатури з тренувальних даних.

## Що встановлено

| MCP | Де | Для чого |
|-----|-----|----------|
| **context7** | `~/.cursor/mcp.json` → `https://mcp.context7.com/mcp/oauth` | Docs будь-яких публічних бібліотек |
| **rust-oxide-dev** | клон `d:\Project\myprog\mcp_rust_game_dev` + launcher | 700+ Oxide hooks, guides, examples; опційно RCON |

Джерела:

- Context7: https://context7.com/docs/clients/cursor
- Rust MCP: https://github.com/montukxd/mcp_rust_game_dev · https://lobehub.com/mcp/montukxd-mcp_rust_game_dev

## Одноразова активація в Cursor

1. **Cursor → Settings → Tools & MCP**
2. Переконайся, що `context7` і `rust-oxide-dev` у списку (після правок `mcp.json` — Reload / рестарт Cursor).
3. Біля **context7** натисни **Authenticate** (OAuth) і увійди.
4. `rust-oxide-dev` має бути green; якщо fail — перевір `node -v` (18+) і файл `d:\Project\myprog\mcp_rust_game_dev\mcp-server\dist\index.mjs`.

Секрети RCON: `d:\Project\myprog\mcp_rust_game_dev\rustkibitka-mcp.env` (**не в git**). Launcher: `start-rustkibitka-mcp.ps1`.

Локальний шлях: `RUST_SERVER_PATH=…/server/runtime` + junction `oxide` → `carbon` (runtime gitignored).

## Slash-команди

| Команда | Що робить |
|---------|-----------|
| `/ctx7` | Context7: docs зовнішніх бібліотек |
| `/rust-docs` | Oxide/Carbon hooks і API через rust-oxide-dev |
| `/rust-mcp` | Повний чеклист MCP |
| `/serena` | Правки коду |
| `/plan` | Складний план (sequential-thinking) |

У чаті також можна писати: «use context7» / «подивись hook OnClientCommand через rust-docs».

## Як агент має користуватись

### Research (завжди перед новим API)

```
rust_docs_search_hook → rust_docs_get_hook
rust_docs_search_api / rust_docs_get_examples
resolve-library-id → query-docs   # Context7
```

### Implement

Serena → `plugins/**/*.cs` → локальний copy + `c.reload`.

### Deploy tools MCP (`rust_plugin_push` тощо)

**Не автозапускати** у цьому репо:

- стек **Carbon** (`c.reload`), MCP орієнтований на Oxide (`o.reload`);
- діє **local-first-then-vps**;
- код іде через Serena, не через сліпий push у runtime.

Дозволено за явним запитом: `rust_server_status`, `rust_read_logs`, docs tools, рідко local push після узгодження.

## Оновлення MCP-клону

```powershell
git -C d:\Project\myprog\mcp_rust_game_dev pull --ff-only
```

## Troubleshooting

| Симптом | Дія |
|---------|-----|
| context7 Needs auth | Authenticate OAuth у Settings → MCP |
| rust-oxide-dev не стартує | Node 18+; перевірити launcher + `.env` |
| «oxide/ folder not found» | Junction `server/runtime/oxide` → `carbon` |
| Reload не той | На Carbon завжди `c.reload`, не `o.reload` |
