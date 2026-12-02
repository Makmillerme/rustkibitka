# Селітра — FarmSaltpeter 1.1.0

## Carrier
paper + skin **3848576658**, name Селітра. Sticker: branding/stickers/saltpeter.png

## Why MixingTable failed (1.0)
Vanilla MixingTable allow-list rejects paper & fertilizer → items could not be inserted; no UI recipe (by design — auto-mix).

## 1.1 fixes
- CanAcceptItem → CanAccept for saltpeter + fertilizer
- Q GP nerf via ItemBlueprint.amountToCreate (×0.5), restore on unload
- Chat tip on open table
- Auto-mix unchanged: fert2+coal1→SP; S20+C20+SP1→GP10

## Note
Vanilla recipe list will never show селітра — put ingredients in table, wait for auto mix.
