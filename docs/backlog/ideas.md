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

**Суть:** З адмін-панелі спавнити scientists, Bradley, patrol heli; опційно кіти на NPC. Helli-like combat bots — окремий довгий трек (BotReSpawn / custom AI), не змішувати з фазою A. Деталі: `mem:adm-npc-spawn-research-2026-12-03`.

**Статус:** Відкладено (фаза A готова до впровадження за згодою). Road Bradleys (wipe-event) уже вимкнено плагіном `RoadBradleyGuard`.
