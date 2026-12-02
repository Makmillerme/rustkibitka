# FarmAntiradSyringe 1.0.4 (2026-12-01)

Skin 3849050205 on syringe.medical. Name Антирадіаційний шприц. It does not replace the vanilla syringe card.

Craft in /craft, category medical: 1 plain syringe + 2 antiradpills, workbench 2, 5 seconds, output 1. Menu icon is carbon/data/antirad-syringe.png so the grid does not show the plain syringe. Information box shows the vanilla syringe effects plus Протидія радіації +70% на 5 хв. Ingredients are StrictSkin so the crafted syringe is not consumed as the plain one.

Client tea-buff / FileStorage PNG workarounds were removed. The item is a skinned syringe.medical that heals exactly like vanilla. Craft stays in medicine: 1 plain syringe + 2 antiradpills, workbench 2, 5 seconds. Menu icon is ItemId+SkinId again. No ExtraStats radiation line and no OnHealingItemUse / OnPlayerRevive hooks. Custom inventory will carry future anti-rad UX.

Admin: /giveantirad. Perm farmantiradsyringe.admin.

Local load: FarmAntiradSyringe 1.0.0, FarmCraftMenu custom crafts 3. VPS was not touched.
