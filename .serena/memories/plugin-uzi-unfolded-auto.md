# UziUnfoldedAuto (superseded → FarmWeaponModes component 1)

Do not re-add `UziUnfoldedAuto.cs`.

Uzi logic lives in `FarmWeaponModes` v2.3+ as **Component 1** behind `UziUnfoldedFullAuto`.

Critical: unfolded stock is client semi. Server autofire must use `CanShootNowUzi` (cooldown-window bypass), never M16 `CanShootNowM16Auto`.
