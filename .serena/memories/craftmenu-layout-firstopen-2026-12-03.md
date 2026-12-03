# CraftMenu layout notes (2026-12-03)

## 0.4.30
- **LeftShift = 70f** on `UiMain` OffsetMin/Max — весь блок меню зсунуто вліво (не FramePadLeft смуга).
- FramePad лишається рівний 8.

Раніше LeftShift=0 через підозру на clip cats; clip був race first-open. Якщо треба ще лівіше/правіше — крутити `LeftShift` (орієнтир gutter ~77px при MainW=1126).

Див. також live-sync `mem:craftmenu-live-sync-2026-12-03`.