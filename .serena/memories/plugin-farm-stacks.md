# Stacks (farm resource/component stacks)

**Файл:** `plugins/rates/Stacks.cs`
**Автор Info:** Hazyava
**Поточна версія:** **1.1.1** (2026-12-03)

## Поведінка
- Explicit: wood/stones/*ore/refined/sulfur/charcoal → 5000
- **cloth → 2000**, **metal.fragments → 1000** (ForceStack на LoadConfig)
- Component → 50, skip `vehicle.*`
- Unload restore

Деталі: `mem:stacks-smelted-components-2026-12-03`, `mem:craftmenu-live-sync-2026-12-03`