# CraftMenu 0.4.5: native tabs clickable (2026-12-02)

Cannot show native tabs without opening the craft screen — they are part of that client UI. Fix: CUI root clipped to AnchorMin y=0.14 / AnchorMax y=0.895 so native top tabs (Clan/Contacts/Inventory) and the belt stay uncovered and clickable; opaque ColFrame still covers the native craft body. RootCenterShiftY compensates parent center. Exact cover size still pending screenshot.
