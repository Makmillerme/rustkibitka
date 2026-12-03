# Stacks 1.1.0 — smelted + components

**Дата:** 2026-12-03

## Зміни (plugins/rates/Stacks.cs)
- Version **1.1.0**
- Explicit resource stacks @ **5000**: wood, stones, metal.ore, sulfur.ore, hq.metal.ore, cloth, **metal.fragments**, **metal.refined**, **sulfur**, **charcoal**
- Auto: усі `ItemCategory.Component` → **50**, крім shortname `vehicle.*`
- Config: `DefaultStack`, `ComponentStack`, `EnsureStack` на LoadConfig для міграції старого JSON
- Unload відновлює оригінальні stackable

## VPS verify (Carbon.Core.log)
`Stacks v1.1.0: resources=10 → 5000, components=51 → 50`

## Повʼязано
- `mem:plugin-farm-stacks`