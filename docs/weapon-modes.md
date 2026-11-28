# Farm Weapon Modes

Один плагін: [`plugins/FarmWeaponModes.cs`](../plugins/FarmWeaponModes.cs) **v2.7.0**  
Конфіг: `server/runtime/carbon/configs/FarmWeaponModes.json`  
Приклад: [`server/cfg/FarmWeaponModes.json.example`](../server/cfg/FarmWeaponModes.json.example)

## Увімкнення / вимкнення

```json
{
  "UziUnfoldedFullAuto": true,
  "M16A2FireModes": true,
  "NotifyModeChange": true,
  "M16AutoUseLrFireRate": true
}
```

Після змін: `c.reload FarmWeaponModes`.

Чат: `/wmodes` — статус. `/fm` або `/wauto` — перемикання режиму (**лише M16**).

## Компоненти

| # | Зброя | Shortname | Поведінка |
|---|-------|-----------|-----------|
| 1 | Uzi | `smg.uzi` | Відкритий (unfolded) приклад → server full-auto |
| 2 | M16A2 | `m16a2` | **M**: Burst ↔ Auto; Auto ≈ LR-300 recoil / FX / firerate |

## Перемикання

| Зброя | Як перемкнути | Крапки |
|-------|----------------|--------|
| M16 | **M** (`ToggleFireMode` RPC) | ваніль/`Reserved6` |

## Автозавантаження після старту сервера

Carbon підхоплює всі `*.cs` з `server/runtime/carbon/plugins/` при старті.  
Джерела в репо: `plugins/*.cs` — треба скопіювати в runtime (деплой / `Copy-Item`).
