# MCP: Context7 + rust-oxide-dev (2026-12-04)

## Installed (global `~/.cursor/mcp.json`)
- `context7` → `https://mcp.context7.com/mcp/oauth` (user must Authenticate in Cursor UI).
- `rust-oxide-dev` → `powershell -File d:\Project\myprog\mcp_rust_game_dev\start-rustkibitka-mcp.ps1`
  - Secrets: `d:\Project\myprog\mcp_rust_game_dev\rustkibitka-mcp.env` (gitignored)
  - `RUST_SERVER_PATH` = `…/rustkibitka/server/runtime`
  - Junction: `server/runtime/oxide` → `carbon` (runtime gitignored)

## Clone
`d:\Project\myprog\mcp_rust_game_dev` (outside rustkibitka git) — https://github.com/montukxd/mcp_rust_game_dev

## Project docs / commands
- `docs/mcp-rust-context7.md`
- `/ctx7` `/rust-docs` `/rust-mcp`
- skill `.cursor/skills/rust-docs-mcp`
- rule `.cursor/rules/rust-docs-mcp.mdc` (globs plugins/**/*.cs)

## Policy
- Prefer **docs tools** always for hooks.
- Do **not** auto `rust_plugin_push` (Oxide `o.reload`); Carbon = `c.reload` + local-first + Serena.
