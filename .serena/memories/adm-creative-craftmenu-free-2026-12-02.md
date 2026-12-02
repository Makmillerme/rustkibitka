# Free craft/build fix (2026-12-02)

## Why it looked broken
- AdmCreative flags were already ON with /at (diag: ShouldFreeCraft/Build=True).
- CraftMenu always took ingredients itself and never asked AdmCreative → /craft not free.
- Free build without CreativeModeFlag: client blocks placement when inventory has no wood/stone (red ghost). Vanilla only free-builds when IsInCreativeMode && freeBuild. CreativeModeFlag stays false (breaks holding items).

## Fix
- AdmCreative 1.2.0: Call APIs `IsFreeCraft(ulong)`, `IsFreeBuild(ulong)`; `AdminBuildMaterialPack` default true; tops up wood/stones/frags/hq on ApplyFor and when equipping planner/hammer.
- CraftMenu 0.3.1: PluginReference AdmCreative; FreeCraftOn(); MaxCraftable/Custom return max when free; TryEnqueueCraft/Custom skip Take and speed up to 0.15s when free.
- Local runtime AdmCreative.json AdminBuildMaterialPack set true. After reload, re-apply session (/at off/on or toggle creative) to top up inventory.
- VPS untouched.
