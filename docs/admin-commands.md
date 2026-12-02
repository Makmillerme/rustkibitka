# Адмін-команди Hazyava / FarmKibitka

Короткий довідник для модерації. FOSS-плагіни + first-party `AdmTool`.

## Швидкий старт

1. `ownerid` / Carbon group `admin` + права (`c.grant` — **не** роздавай `nteleportation.blocktpmarker` через `*`).
2. У грі: **`/admin help`** — короткий список команд.
3. Панель гравців: **`/padmin`**
4. Бойовий режим адміна: **`/at on`** / **`/at off`**
5. ТП до гравця: **`/tp <нік>`**
6. Перевірка репорту: **`/vanish`** → політ → **`/radar`** + **`/radar vision`** (лише вручну; автозапуск вимкнено)

Автозапуск: не видавай `vanish.permanent` і `adminradar.auto`. Після `c.grant user <id> *` ці два права треба відкликати.

---

## AdmTool (`/at`)

Потрібен server admin (`authLevel >= 1` або Owner/Moderator у `users.cfg`).

| Команда | Дія |
|---------|-----|
| `/at` або `/admtool` | Toggle ON/OFF |
| `/at on` | God + infinite ammo (усі стволи в поясі + Uzi/M16 auto через WeaponModes) + unbreakable + bots ignore + bow rockets |
| `/at off` | Вимикає god/ammo/bow (**у т.ч. Uzi/M16 auto**). Free craft/build/BP для auth-адміна **лишаються** (AdminAlways*) |
| `/at status` | Статус |
| `/atsurface` | Підняти себе над текстурою |
| `/giveadmin <нік>` / `/addadmin <нік>` | Видати owner (потрібен authLevel 2); гравцю краще перезайти |

TP у цьому плагіні **немає** — використовуй NTeleportation.

---

## NTeleportation

| Команда | Дія |
|---------|-----|
| **`/tp <гравець>`** | **Ти → до гравця** |
| `/tp <A> <B>` | Телепорт A до B |
| `/tp x y z` | На координати |
| `/tpn <гравець>` | Поруч із гравцем |
| `/tpb` | Назад |
| `/tpl` / `/tpsave` / `/tpremove` | Збережені точки |
| `/tpr` / `/tpa` / `/tpc` | Запит / accept / cancel (гравці) |
| `/home` … | Дома (якщо увімкнено) |

Також у **`/padmin`**: «Teleport To Player» (ти → він) і «Teleport Player» (він → ти).

---

## PlayerAdministration

| Команда | Дія |
|---------|-----|
| `/padmin` | CUI: kick/ban/mute/freeze/heal/kill/TP/spectate/inv |

Кнопки **Godmode** у UI мертві без окремого плагіна Godmode — god через **`/at on`**.

---

## AdminRadar

| Команда | Дія |
|---------|-----|
| `/radar` | ESP on/off |
| **`/radar vision`** | **Стрілки напрямку погляду** (перевірка «просвіту») |
| `/radar ext` | Розширена інфа (зброя в руках тощо) |
| `/radar online` | Лише онлайн |
| `/radar help` | Фільтри |

Флоу чеку WH: `/vanish` → noclip → `/radar vision` → дивись, чи стрілка «дивиться» крізь стіни на лут/гравців без LOS.

---

## Vanish / Remover / Inventory / Owner / Finder

| Команда | Дія |
|---------|-----|
| `/vanish` | Невидимість |
| `/inv` / `/invspy` | Інвентар (Vanish; дубль з InventoryViewer) |
| `/viewinv` / `/inspect` `[нік]` | InventoryViewer |
| `/remove` | Режим видалення (`/remove admin`, `all`, …) |
| `/prod` / `/prod2` | Хто власник entity |
| `/setowner` `/own` `/unown` `/auth` | Owner/auth |
| `/find …` | Пошук гравців/шаф/білдів; `/find tp <id>` |

---

## BowRockets

| Команда | Дія |
|---------|-----|
| `/br` / `/bowrockets` | Toggle ракет з лука (якщо не керується `/at`) |

При `/at on` ракети з лука вмикаються через `AdmToolSet`.

---

## Примітки

- Не роздавай `c.grant user <id> *` без відкликання `nteleportation.blocktpmarker` — інакше «Вам заблоковано використання маркера телепортації».
- LocalGod / LocalAmmo **видалені**; усе в `AdmTool` 1.5.0+.
- UK lang для FOSS: `deploy/lang/uk/`.
