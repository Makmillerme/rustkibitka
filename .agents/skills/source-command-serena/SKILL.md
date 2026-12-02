---
name: "source-command-serena"
description: "Migrated source command `serena`"
---

# source-command-serena

Use this skill when the user asks to run the migrated source command `serena`.

## Command Template

# serena

Використовуй у **режимі Agent** після **закриття Plan** (`/plan`). Усі правки коду — **Serena MCP** (`user-serena`), крім fallback у `serena-editing.mdc`.

## Перед початком

1. `activate_project` → `{"project": "d:\\Project\\myprog\\rustkibitka"}`
2. Проєкт: `rustkibitka`
3. Плагіни в `plugins/`, не Next.js `app/`

## Інструменти

`find_symbol`, `get_symbols_overview`, `replace_symbol_body`, `replace_content`, `read_file`, `create_text_file`, `search_for_pattern`, `write_memory` / `read_memory`.

## Після змін

`write_memory` у `.serena/memories/`.

Команда: **/serena**
