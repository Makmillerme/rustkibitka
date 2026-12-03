# Stacks (farm resource/component stacks)

**Файл:** `plugins/rates/Stacks.cs`
**Автор Info:** Hazyava
**Поточна версія:** **1.1.0** (2026-12-03)

## Поведінка
- `Enabled`, `DefaultStack` (5000), `ComponentStack` (50)
- Явний словник `Stacks` для руди/дерева/тканини + smelted (fragments, refined, sulfur) + charcoal
- Після explicit map: усі Component items → ComponentStack, skip `vehicle.*`
- On unload: restore `_original` stackable

## Deploy
SCP → `/opt/rustkibitka/carbon/plugins/Stacks.cs` (auto-reload).
Останній лог: resources=10→5000, components=51→50.

Деталі релізу: `mem:stacks-smelted-components-2026-12-03`