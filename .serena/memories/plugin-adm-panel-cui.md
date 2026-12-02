# AdmPanel v3.0.0 (plugins/admin/custom/AdmPanel.cs) + AdmTool v1.7.0

Дата: 2026-12-01. Статус: компіляція ОК, плагіни завантажені, панель відкривається (скріншот Main). Кліки по вкладках Tools/World/Players, блимання і блокування команд вручну — НЕ перевірені (юзер користувався ПК, GUI-тест перервано).

## Критичне правило Carbon
`Plugin.Call` НЕ бачить `public` методів і ненадійний з overload. Крос-плагінні API = `private`, одна сигнатура
(AdmTool.IsAdmToolActive/SetActive/PanelAllow, AdmCombat.GetFeature/SetFeature/OnAdmSession, AdmCreative.ApplyFor/ClearFor, BowRockets.SetSessionBow/IsSessionBowOn, items API_AdminSpawn/API_Create, AdminRadar.IsRadar).
Carbon-версія: `arg.FullString` = StringView (без `??`, використовуй .ToString()); BuildingPrivlidge.authorizedPlayers = список ulong.

## Команди тільки через панель
AdmTool.OnPlayerCommand/OnServerCommand блокують для адміна всі GatedCommands (at, vanish, radar, remove, viewinv, padmin, find, prod, tp*, home..., br...)
без токена. Панель викликає `AdmTool.Call("PanelAllow", uid, cmd)` (TTL 4 с) перед `chat.say "/cmd"` (RunChat). `espgui` (UI радара) з консолі не блокується. В чаті лишаються /admin та /craft.

## Вкладки
Main (бій/режими/ТП по мітках+Підняти+Назад нативно), Tools (Radar ext/ui/online/buildings/drops + /prod, з поясненнями),
World (час: ConVar.Env.time/progresstime/redMoon; погода: ConVar.Weather.rain/fog/thunder/wind/rainbow/cloud_coverage, -1=авто; стан себе),
Spawn (автокаталог), Players (список Online/Sleep/Bans + пошук; деталі: ТП до/до мене/шафа/ліжко, heal, recover, resetmeta, hurt, inv(/viewinv), strip, resetbp, mute, kick, ban/unban, kill;
небезпечні — підтвердження 2-м кліком). Не портовано з FOSS PlayerAdministration: freeze, backpack, godmode цілі, spectate, perms.
Баг з v2: відключені кнопки гравців мали команду admpanel.master → тепер відключені = Panel без команди.

## Блимання
Дві причини блимання у v2: повний Destroy/Rebuild кореня на кожну дію + подвійне оновлення. В v3: шел (root/dim/card) будується один раз;
шари Header/Tabs/Body/Footer і окремі рядки перемикачів (RefreshRows) / PlList / PlDetail перемальовуються вибірково (Refresh/RefreshRows/RefreshPlayers).

## Debug
`admpanel.show [main|tools|world|spawn|players] [on|off]` через RCON (лише сервер). Підчас RCON-вмикання GrantAdminSessionPerms дає 0/128 (артефакт контексту, в грі 128/128).
Finder перехоплює RCON `find`.

## Нотатки
- Organizer Copy-Item оновлює timestamp => Carbon сам перезавантажує (15-25с).
- GUI-тести через computer-use ризиковані, коли юзер працює на тому ж ПК (він перемикає вікна).
- plugins/FarmWeaponModes.cs — сирота в корені, не в manifest.
