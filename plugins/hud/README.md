# HUD

Плагіни інтерфейсу поверх гри.

## MiniMapRound 1.0.8

Кругла мінікарта у правому верхньому куті. Автор: MixMods ([directory.mixapps.store/listing/minimap-round](https://directory.mixapps.store/listing/minimap-round)). Файл збігається з опублікованим SHA-256 `5017f4f0f1b9c203e2ddf6eb8446e6668ee6001f95f1a3f6f0793009747a8f10`.

Ліцензія: [`LICENCE.txt`](LICENCE.txt). Можна запускати і змінювати на своїх серверах. Не можна продавати чи викладати на інші майданчики.

| Що | Де лежить |
|----|-----------|
| Код | `MiniMapRound.cs`. Organizer копіює його в `carbon/plugins/`. |
| Картинки | `data/MiniMapRound/` (`mask.png`, `ring.png`, `player.png`). Organizer копіює їх у `carbon/data/MiniMapRound/`. Без них карта квадратна, без рамки і з помаранчевим маркером. |
| Конфіг | `carbon/configs/MiniMapRound.json`, створюється при першому завантаженні. |

Команди: `/roundmap` сховати чи показати, `/roundmap in` і `/roundmap out` змінити масштаб (три кроки). Дозволів немає: карту бачать усі, хто підключився.

Кнопка HUB у конфігу викликає `mixcore.hud open` і не показується, поки не завантажений MixCore.
