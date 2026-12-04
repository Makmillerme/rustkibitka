# rust-docs

Досліджуй Oxide/uMod/Carbon API через **rust-oxide-dev** MCP (docs tools), **до** написання коду.

## Обовʼязково

1. `rust_docs_search_hook` — ключові слова (OnClientCommand, CUI, …)
2. `rust_docs_get_hook` — точна сигнатура + приклад
3. `rust_docs_search_api` / `rust_docs_get_examples` — таймери, CUI, data, permissions
4. `rust_docs_browse` — якщо неясно, куди дивитись

## Стек rustkibitka

- Мод-фреймворк: **Carbon** (не Oxide паралельно)
- Код правити через **Serena**; деплой — local-first (`c.reload`), не `rust_plugin_push` без явного «деплой/reload»
- MCP шле `o.reload` — на Carbon за замовч. не покладатись; використовуй docs + наші скрипти

## Після research

Коротко: які hooks/API, що імплементуємо далі.

Команда: **/rust-docs**
