# FarmSaltpeter 1.5.0 (2026-12-01)

Mixing table is vanilla again. The mix button, table allow-list patch, and custom mix recipes are gone. On load the plugin strips fertilizer and the carrier shortname from MixingTable.onlyAllowedItems if a previous version appended them.

Recipes live in FarmCraftMenu via API_Recipes():
- saltpeter (1.5.4): fertilizer 30 + charcoal 10 → 10, 1s, workbench 1. Name Селітра. Description is flavor text, no carrier mention. create=saltpeter calls API_Create.
- gunpowder (1.5.5): charcoal 30 + sulfur 20 + saltpeter 20 (skin) → 10 in /craft, workbench 1. The vanilla craft blueprint and the mixing-table recipe are both forced back to yield 10 if a previous nerf left them lower. Ingredients of the native mixing recipe are not edited. There is no OnItemCraftFinished or amountToCreate nerf anymore.

Carrier is still coal shortname, skin 3848576658, stack raised to 1000 while loaded. Drop is allowed. Other skins on the same item do not stack with saltpeter and are not accepted as the gunpowder ingredient.
