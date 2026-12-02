# Plugin Organizer

Carbon вантажить лише **плоский** `carbon/plugins/*.cs`. У репо тримаємо дерево категорій; цей каталог — **контролер**.

## Як додати плагін

1. Поклади `.cs` у відповідну папку (`admin/custom`, `menus`, `items`, …).
2. Додай ім’я файлу в [`manifest.json`](manifest.json) у потрібну категорію.
3. Запусти з кореня репо:

```powershell
.\deploy\plugin-organizer.ps1
```

На VPS: `bash deploy/plugin-organizer.sh` (або через `vps-update.sh`).

## Не робити

- Не класти підпапки категорій у live `carbon/plugins/`.
- Не зливати всі плагіни в один `.cs`.
