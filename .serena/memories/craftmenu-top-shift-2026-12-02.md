# 2026-12-02 CraftMenu lowered
- plugins/menus/CraftMenu.cs: const TopShift = 54f. UiMain offsets y -244/310 -> minus TopShift; DrawTabs (inventory/craft buttons) 324/364 -> minus TopShift. Result: tab buttons' top edge at 50 ref px from the top = same as AdmPanel card top (CardH 620 centered in 720). Frame bottom ends ~54 px above the screen bottom. Not verified visually in game.
