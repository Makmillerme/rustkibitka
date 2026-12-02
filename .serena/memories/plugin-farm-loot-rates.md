# FarmLootRates v1.2.0

## Components
×1.5 from barrels/crates (unchanged).

## Blueprints (WB0–1 small / WB2 mid / WB3 books)
Reshape vanilla BP loot: chance + random Min–Max (clone if need more).

| Tier | Small | Mid | T3 (books) |
|------|-------|-----|------------|
| Barrel | 1 | — | — |
| Normal | 1–3 | 0–1 @22% | — |
| Military (`crate_normal_2`+) | 2–5 | 1–3 @40% | 0–1 @28%; strip small if mid/T3 |
| Elite / Top | rare 1–2 @8–12% | **XOR** 2–5 | **XOR** 2–3 |

Elite/Top: exclusive mid OR books (~55% books when both spawned).

## File
`plugins/FarmLootRates.cs`
