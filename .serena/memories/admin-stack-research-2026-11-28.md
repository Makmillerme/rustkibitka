# Admin stack research 2026-11-28

## Verdict
Writing a full admin suite from scratch in FarmAdmTool is mostly redundant. Prefer established plugins.

## FOSS (uMod) — Carbon-tested pieces
- **Admin Panel** (nivex/Mabel) — HUD buttons; needs companions
- **Player Administration** (ThibmoRozier) — `/padmin` GUI: kick/ban/mute/freeze/spectate/tp/heal
- **Godmode** (dFxPhoeniX)
- **Vanish** (Whispers88)
- **AdminRadar** (with Admin Panel)
- **NTeleportation** (nivex) — `/tp` and more
- Remover Tool — common for admin remove

## Paid all-in-one
- Codefling **Admin Menu** ~$30 — players, perms, convars, plugins, give items (Carbon OK)
- **ServerPanel** — previously rejected (paid / shop direction)

## Keep custom
Farm* gameplay (Hazyava, rates, recyclers, weapon modes). Slim FarmAdmTool or make `/at` call Godmode/Vanish APIs.

## Vanilla
CreativeMode + freebuild convars for free build/craft UI — not a plugin pack.
