# Admin NPC / combat bots research (2026-12-03)

## Git
Pushed `main` to origin through `f42c2e0` (CraftMenu blink+DLC + prior craft fixes). Discarded accidental AdmPanel indent-only dirty file.

## AdmPanel today
Spawn tab = items + curated **vehicles** (mini, scrap heli, attack heli, CH47…). No scientist / BradleyAPC / PatrolHelicopter combat event spawns.

## What user wants
1. Spawn scientists (any type) from admin UI.
2. Dressable humanoid NPCs that act like players.
3. Spawn Bradley + patrol heli.
4. Inspired by Helli’s Aimtrain: bots that strafe, shoot, place walls, jump, grenades.

## Reality check
- **Vanilla prefab spawn (easy):** `GameManager.server.CreateEntity` for ScientistNPC variants, `bradleyapc`, `patrolhelicopter` — AI is Facepunch scientist/APC/heli AI, not player-like building/grenades.
- **Dressable “player-like” NPCs:** need kit loadout on `ScientistNPC`/`HumanNPC` (BotReSpawn + Kits, or custom). Still scientist locomotion/combat, not full player controller.
- **Helli’s Aimtrain:** proprietary closed stack; not a public plugin you copy. Public ecosystem: paid **BotReSpawn** (Steenamaroo, Codefling), older free BotSpawn dead; aim-train plugins (e.g. Recoil Training Ground) are separate products. Building Helli-parity AI (walls, jumps, nades, peeks) from scratch = large custom AI project (weeks/months), not a quick AdmPanel row.

## Suggested phases
A. AdmPanel «Події/NPC»: spawn Bradley, Patrol Heli, scientist prefab picker in front of admin.
B. Optional Kit profiles on spawned scientists (weapon/clothes).
C. Evaluate buy/integrate BotReSpawn or dedicated aim-bot plugin vs custom AI — do not invent Helli clone without explicit long project.