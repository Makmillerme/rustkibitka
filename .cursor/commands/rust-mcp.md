# rust-mcp

Повна інструкція MCP для Rust-плагінів у цьому проєкті: читай `.cursor/MCP_SETUP.md` і `docs/mcp-rust-context7.md`.

## Швидкий чеклист

1. **/rust-docs** — hooks/API (rust-oxide-dev)
2. **/ctx7** — docs зовнішніх lib (Context7)
3. **/serena** — правки `.cs`
4. Локальний `c.reload` → лише потім VPS за правилом local-first

## MCP servers

| Імʼя | Призначення |
|------|-------------|
| `context7` | Актуальні docs бібліотек |
| `rust-oxide-dev` | Oxide hooks/guides + (опційно) RCON/deploy |
| `user-serena` | Код і памʼять |

## Auth

Context7: Cursor → Settings → Tools & MCP → `context7` → **Authenticate** (OAuth).

Команда: **/rust-mcp**
