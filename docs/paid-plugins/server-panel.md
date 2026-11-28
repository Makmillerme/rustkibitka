# ServerPanel (Hazyava)

BloodRust-рівень меню: категорії, кольори, сторінки. Плагін [Server Panel](https://codefling.com/plugins/server-panel) (Mevent).

## Встановлення

1. Купити ServerPanel (+ розпакувати усі `.cs` з пакету в `third_party/paid/`).
2. `powershell -File deploy/install-paid-plugins.ps1`.
3. Опційно Image Library (free) — той самий скрипт з `-ImageLibrary`.
4. Permissions:
   ```
   c.grant group default serverpanel.use
   c.grant group admin serverpanel.edit
   ```
   (точні імена permission перевірити після першого load у `c.plugins` / lang файлі).
5. Команда відкриття: зазвичай `/sp` або налаштовується в config — один canonical command, без паралельного Info UI.

## Базові сторінки (UA)

Створити через in-game editor (`serverpanel.edit`) або data JSON після першого запуску.

### Home

- Заголовок: **Hazyava**
- Текст: коротко про ваніль+Carbon, farm rates, Discord/wipe placeholder.
- Branding: logo/header уже в `server.cfg` (`server.logoimage` / `server.headerimage`).

### Правила

- Без чітів / макросів на aim.
- Повага до гравців; рейд — за правилами wipe.
- Адмін-рішення фінальні.

### Команди

| Команда | Хто | Опис |
|---------|-----|------|
| `/bpup` | усі | 10× Blueprint Page → Book |
| `/fm` | усі | fire mode (де дозволено) |
| `/sp` | усі | це меню |
| `/admtool` | admin | god+ammo (local + FarmAdmTool) |

### Discord / Wipe

- Placeholder URL Discord.
- Дата wipe — оновлювати вручну перед вайпом.

## Image Library

Якщо UI тягне URL і ловить 429 — увімкни Offline / локальний storage Image Library або зменш remote icons.

## Пізніше (поза скоупом)

Shop / Kits / Quests через Mevent Hub — окремий backlog, коли буде економіка.
