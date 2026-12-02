# Hazyava Shop → Outpost Extra1 (map-relative)

**Version:** 1.3.3

## Problem
Absolute XYZ breaks on other maps. Auto-takeover of `npcvendingmachine_farming` by distance to `MonumentInfo.transform.position` is wrong: compound **root** on seed 12345 is `(92.79, 29.79, 629.05) yaw=240.7`, while the Extra1 **wall frame** (courtyard) is `(738.68, 25.67, 479.22) yaw=225`.

Bad takeover grabbed farming near the root `(66.57, 30.17, 644.82)`.

## Fix
- Resolve Extra1 via **monument-local** offset (compound.prefab space):
  - `FarmLocal = (-447.13, -4.12, -489.59)`, `FarmLocalYaw = -15.7`
  - `world = outpost.TransformPoint(local)`, `yaw = monumentYaw + localYaw`
- Snap any farming NPC to that slot (unparent + teleport); else spawn Components clone there.
- Reject calibrated locals with horizontal magnitude &lt; 200 (near-origin junk).
- Commands: `hazyavashop.auto`, `hazyavashop.diag`, place/placefrom for manual.

## VPS verify (2026-12-02)
`Газява snapped farming → Extra1 (was 692.2m away)` then `took Over Outpost Extra1 @ (738.68, 25.67, 479.22) yaw=225.0`.

Seed/worldsize same as local: 12345 / 3500. Join: steam://connect/173.242.62.135:28015