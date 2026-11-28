FarmBowRockets v1.0.0

## Behavior
- Hunting bow / compound bow / crossbow fire a volley of `rocket_basic` (default count=5) on OnWeaponFired.
- Enabled by default for everyone (`RequirePermission=false`).
- Toggle: `/bowrockets` or `/br`.

## Config
- server/runtime/carbon/configs/FarmBowRockets.json after first load
- RocketCount, Spread, Speed, SpawnForward, BowShortnames

## Files
- plugins/FarmBowRockets.cs → server/runtime/carbon/plugins/

## Serena C# LSP (2026-11-28)
- C# IS supported by Serena (`csharp` Roslyn needs .NET 10+ + pwsh; alt `csharp_omnisharp`).
- Was disabled: `.serena/project.yml` had `language_servers: []` → Active language servers empty → replace_content/find_symbol fail.
- Now set to `csharp_omnisharp` + stub `FarmKibitka.Plugins.csproj` / `FarmKibitka.sln`.
- Machine has dotnet 6+8 only, no pwsh, no OmniSharp preinstalled.
- After enabling, activate_project alone did not start LS in running MCP — may need Serena MCP restart / Cursor reload.
- create_text_file / write_memory work without LSP; symbol edits need LS.
