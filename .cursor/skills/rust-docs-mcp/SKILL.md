---
name: rust-docs-mcp
description: >-
  Look up Rust (game) Oxide/Carbon plugin hooks and API via rust-oxide-dev MCP
  and library docs via Context7. Use when implementing or debugging Carbon/C#
  plugins, CUI, RCON hooks, or when the user runs /rust-docs or /ctx7.
---

# Rust docs MCP (Carbon)

## When to use

- New plugin feature, unfamiliar hook, CUI/timer/data pattern
- User says `/rust-docs`, `/ctx7`, `/rust-mcp`, or «подивись у docs»

## Research order

1. **rust-oxide-dev** docs (preferred for game hooks):
   - `rust_docs_search_hook` → `rust_docs_get_hook`
   - `rust_docs_search_api` / `rust_docs_get_examples` / `rust_docs_browse`
2. **Context7** for non-Rust-game libraries (`resolve-library-id` → `query-docs`)
3. Repo code + Serena memories — only after docs for signatures

## Hard rules for rustkibitka

- Framework is **Carbon**, not parallel Oxide.
- Edit plugins via **Serena**; do not invent hook signatures from training data.
- Do **not** auto-call `rust_plugin_push` / file watchers. Deploy: copy to `server/runtime/carbon/plugins` + `c.reload` (local-first). VPS only after local OK or explicit ask.
- MCP reload command is `o.reload` — treat as Oxide-oriented; on Carbon use `c.reload` via existing RCON scripts.
- Junction `server/runtime/oxide` → `carbon` exists only so MCP path checks pass; source of truth remains `plugins/` in git + Carbon tree.

## After research

Summarize hooks/API found, then implement with Serena.
