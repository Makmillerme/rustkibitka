# 2026-12-02 CraftMenu lowered (corrected)
- plugins/menus/CraftMenu.cs: const TopShift = 10f (first attempt 54f was too low per user). UiMain offsets y -244/310 and DrawTabs 324/364 minus TopShift. Tab buttons' top edge is now 6 ref px from the screen top = same as the 6 px gap between buttons and the frame (originally -4 px, clipped by the screen edge). Not verified visually.
