# Weather + CraftMenu update (2026-12-01)

## Weather (AdmPanel)
- Root cause: ConVar.Weather.* property sets only change server state; clients get them only via `ServerMgr.SendReplicatedVars("weather.")` (console-issued convars do that automatically, weather.load calls it explicitly). Server computed rain -> player wetness grew (so 'heal adds wetness' was the storm preset, not heal). Fix: SetWeather() ends with SendReplicatedVars. Leftover storm reset to auto via RCON weather.* -1.
- Heal itself (World tab 'heal') only Heal()+StopWounded+bleeding; 'all' also feeds (hydration max).

## CraftMenu (v0.3.0 file, plugins/menus/CraftMenu.cs)
- Double click on a grid cell = craft (server-side RegisterClick, window 0.7 s, same item must already be selected; uses st.CraftCount). Shared CraftSelected()/AfterCraft().
- Grid shows only learned BPs (HasBlueprint); craftable (MaxCraftable>0 / MaxCraftableCustom>0) first, then learned-without-resources with grey veil ColVeil. Lock icon removed. Category counts = CountLearned. BuildGridEntries/GridEntry/GridSignature; after craft/cancel the grid is redrawn only if the craftable split changed (RefreshGridIfNeeded; scroll resets then).
- Tabs: order swapped (ІНВЕНТАР left, ВИГОТОВИТИ right, active blue); moved up 6 px (offset 324..364) = gap like between left/right blocks.
- Search: CUI InputField Command fires only on Enter/blur (client limitation, IL2CPP client cannot be inspected); live search NOT possible with vanilla CuiInputFieldComponent. Not changed.
- Rust client install: D:\All program\Steam\steamapps\common\Rust (IL2CPP, no managed dlls).
