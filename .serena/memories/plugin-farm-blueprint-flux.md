# FarmBlueprintFlux v1.6.8

## Page → book
Only Outpost **Components**: 10 page → 1 book at index 0.

## Strip safety (1.6.8)
`StripPageBookOffer` must NOT touch **Газява** / Hazyava shops and must not strip merely because books are in inventory (that broke FarmHazyavaShop → Components catalog).
Only strip when `HasPageBookSellOrder` (currency = page).
