# Backlog — відкладені ідеї

## Virtual LAN (Tailscale) для локальних тестів

**Дата:** 2026-11-27

**Суть:** Була спроба Tailscale без port forward. Для Rust + Steam зазвичай ламає auth (`NetworkIdentityFailure`).

**Статус:** Скасовано — Tailscale знято з ПК і з репо. Друзі: LAN або port forward (`docs/local-friend-access.md`).

## FarmServerMenu + обмін кришок Газяви

**Дата:** 2026-11-28

**Суть:** Свій хаб-меню (інфа / фічі / команди). Вкладка обміну «Кришка Газяви» (`glue` skin 3847465403) на цінний лут. Без донатного shop. Газява вже в `HazyavaSoda`.

**Статус:** Відкладено / готово до впровадження після тестів газяви.

## Localhost SESSION «Development Server»

**Дата:** 2026-11-28

**Суть:** На `127.0.0.1` клієнт інколи показує placeholder замість Hazyava branding. Queryport уже ≠ port (28017). Публічний IP / завтра — окрема перевірка.

**Статус:** Відкладено.

## AdmPanel NPC / Bradley / heli spawn

**Дата:** 2026-12-03

**Суть:** Вкладка «НПС» у спавнері (Bradley, patrol heli, scientists) — **фаза A зроблена**. 3.1.5: UA-імена/іконки, смертність shopkeeper/mission через `Hurt(..., useProtection:false)`.

**Статус:** Фаза A+mortal/icons. B/C відкладено.

## plugins/ai — HazyavaBot (player.prefab)

**Дата:** 2026-12-03

**Суть:** Кастомні боти на `assets/prefabs/player/player.prefab` — повний інвентар гравця. Скаффолд: `plugins/ai/HazyavaBot.cs` (`/bot spawn`, `/bot kill`). Далі: AI (рух, бій, кіти). AdmPanel «НПС» лишив лише смертних + «Кастомний бот».

**Статус:** Скаффолд 0.1.0 готовий; AI логіка — далі.
