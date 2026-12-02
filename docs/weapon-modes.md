# Farm Weapon Modes

Один плагін: [`plugins/WeaponModes.cs`](../plugins/WeaponModes.cs) **v2.8.1**  
Конфіг: `server/runtime/carbon/configs/WeaponModes.json`  
Приклад: [`server/cfg/WeaponModes.json.example`](../server/cfg/WeaponModes.json.example)

## Увімкнення / вимкнення

```json
{
  "UziUnfoldedFullAuto": true,
  "M16A2FireModes": true,
  "NotifyModeChange": true,
  "M16AutoUseLrFireRate": true
}
```

Після змін: `c.reload WeaponModes`.

Чат: `/wmodes` — статус. `/fm` або `/wauto` — перемикання режиму (**лише M16**).

## Компоненти

| # | Зброя | Shortname | Поведінка |
|---|-------|-----------|-----------|
| 1 | Uzi | `smg.uzi` | Відкритий (unfolded) приклад → server full-auto (приклад не чіпаємо; ADS лишається). Viewmodel Attack-цикл лише на 1-му клієнтському пострілі — далі `CL_Punch` |
| 2 | M16A2 | `m16a2` | **M**: Burst ↔ Auto; Auto ≈ LR-300 recoil / FX / firerate |

## Перемикання

| Зброя | Як перемкнути | Крапки |
|-------|----------------|--------|
| M16 | **M** (`ToggleFireMode` RPC) | ваніль/`Reserved6` |

## Автозавантаження після старту сервера

Carbon підхоплює всі `*.cs` з `server/runtime/carbon/plugins/` при старті.  
Джерела в репо: `plugins/*.cs` — треба скопіювати в runtime (деплой / `Copy-Item`).
