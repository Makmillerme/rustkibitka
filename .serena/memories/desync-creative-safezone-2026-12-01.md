# Desync / hands / safe zone / vanish (2026-12-01)

## Root cause: cannot hold items
- AdmCreative v1.0.0 set PlayerFlags.CreativeMode on every admin session (config AdminAlwaysCreative=true) + ran creative.togglecreativemodeuser.
- Verified live (screenshots): with CreativeMode ON hotbar items are dim and nothing can be taken in hand; after toggling Creative OFF the M16 is held normally.
- Fix AdmCreative v1.1.0: config `CreativeModeFlag=false` (replaces AdminAlwaysCreative); ApplyFor only unlocks BPs + clears leftover flag; free craft/build are server hooks only; panel switch (now 'Безкоштовний крафт') = `_freeOff` HashSet (ApplyFor removes, ClearFor adds). Removed client RPCs craftLevel/craftMode (StringPool 'no number for string craftLevel' warning, unknown RPC id).
- Never set CreativeMode flag again.

## Safe zone weapons (no convar exists)
- Vanilla: BasePlayer.IsItemHoldRestricted(item): !IsNpc && InSafeZone() && item hostile && !HasPlayerFlag(CombatZone). Used by UpdateActiveItem; client mirrors via flags.
- PlayerMetabolism.RunMetabolism rewrites flags SafeZone=InSafeZone(), CombatZone=InSafeCombatZone() every tick -> forcing CombatZone flag does NOT work (verified: reset within 1 s).
- InSafeZone() = max TriggerSafeZone.GetSafeLevel over BaseEntity.triggers > 0 (has maxAltitude/maxDepth height checks).
- Implementation AdmTool v1.8.0: `_safeWeapons` set + timer.Every(0.4f, SafeWeaponsTick) -> ReleaseFromSafeZones(player): zone.RemoveEntity(player) for each TriggerSafeZone in player.triggers, then SafeZone flag false. Private APIs SetSafeWeapons(BasePlayer,bool)/IsSafeWeaponsOn(ulong). Turned ON with admin session, OFF with session/EnsureNormalPlayerMode. Panel switch 'Зброя в сейв-зонах' (modes index 5, remove-mode index 6).
- Server-side verified (admdiag at Outpost 711,25,465: inSafe=False, no SafeZone flag). In-game holding NOT verified (user aborted the remote-control session).
- Side effect: while ON the 'Безпечна зона' badge disappears for the admin; re-entering zone triggers is handled by the tick.

## Vanish forces fly
- Vanish.cs config `NoClipOnVanish` (json key 'NoClip on Vanish (runs noclip command)') default true -> runs `noclip` console command on vanish. Set false in plugins/admin/foss/Vanish.cs default AND carbon/configs/Vanish.json. Also AboveWorldOnConnect=false.

## Other audit notes
- RCON `perf 1` was toggled and set back to 0.
- Temporary diag plugin AdmDiagTmp.cs (carbon/plugins only) was used and deleted.
- Not fixed / still open: Finder NRE (Finder.cs:387, hijacks `find`), Vanish timer duplicate-key error seen in old archive log (key po_p1suriky[steamid]), stale Farm*.json configs in carbon/configs.
- Cecil trick: Mono.Cecil.dll in RustDedicated_Data/Managed can dump IL of Assembly-CSharp methods from PowerShell (Add-Type; ModuleDefinition.ReadModule).
