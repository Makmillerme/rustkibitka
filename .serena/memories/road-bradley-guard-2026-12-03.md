# RoadBradleyGuard 1.0.0 (2026-12-03)

**Файл:** `plugins/events/RoadBradleyGuard.cs`

Road Bradleys — pre-wipe event (`eventschedulewipeoffset.event_hours_before_wipe`). Не плутати з Launch Site Bradley (`bradley.enabled`).

## Поведінка
- On init: `event_hours_before_wipe 0`
- Purge existing Bradleys far from `launch_site`
- OnEntitySpawned: kill non-launch Bradleys

## VPS
- `server.cfg` += `eventschedulewipeoffset.event_hours_before_wipe 0`
- First load purged **4** road Bradleys.

NPC admin spawn (окремо): `mem:adm-npc-spawn-research-2026-12-03`, backlog `docs/backlog/ideas.md`.