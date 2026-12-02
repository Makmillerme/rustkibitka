# 2026-12-02 Hazyava shop (Газява) moved to Outpost
- Problem: server/runtime/carbon/configs/HazyavaShop.json had PosX/Y/Z = (55.81, 30.98, 623.19) yaw 150.66 (log shows it there since 2026-11-29) - on the current map that is open ground, NOT a town. Current map (size 3500, seed 12345): Outpost = compound.prefab @ (711.44, 25.29, 465.31); Bandit Town @ (58.19, 29.18, -110.08). NPC vendors in Outpost: Components (685.75,25.61,453.75), Weapons (714.5,27.04,446.84), Extra 1 (738.68,25.67,479.22).
- Fix: RCON `hazyavashop.place 701.62 27.09 462.48 272.6` (the Outpost spot from plugin-farm-hazyava-shop memory). Config is in runtime (gitignored); shop spawned OK with 7 orders. Not yet visually verified in game.
- AdmPanel: 'Drop all' button aligned with wear slots: Abs(114,426,196,46) = under the 3rd..6th slot columns (cells start x=14, pitch 50, size 46).
- If the map changes again after a game update, re-place shop with hazyavashop.place / placefrom <player> (aim).
