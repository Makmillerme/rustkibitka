# 2026-12-02 CraftMenu queue: Ctrl+LMB
- Diag showed that player.serverInput.IsDown(BUTTON.*) works while a CUI cursor is open (Shift was reported as buttons=128 on a click).
- Final: corner '›' button and craftmenu.qfwd command removed. In CmdCancel: if serverInput.IsDown(BUTTON.DUCK) (Ctrl) -> CmdQueueForward(arg) (swap with previous; idx>0 only) else CancelJob. Orange close marker stays.
- Ctrl not yet confirmed in game (diag log removed).
