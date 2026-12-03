# HazyavaBot + bare bandit aggro

## HazyavaBot 0.4.0
- Timer AI (not MonoBehaviour): chase via MovePosition + manual HitInfo fire (ServerUse noop on fakes).
- Chat feedback to attacker on hit; Puts `Bot hit`.
- Nameplate `_displayName` + activePlayerList; `/bot team`.

## AdmPanel 3.2.4
- Bare bandit: after `_passiveUntilHurt` unlock → `ForceNpcAggro` (Brain memory + Navigator + boost 15s).
- Root cause: OnNpcTarget veto starved Brain; unlock alone left statue.
- Logs 2026-12-03 ~18:02 showed unlock without return fire → this fix.
