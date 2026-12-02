#!/usr/bin/env python3
"""Rename Farm*.cs plugins: strip Farm from filenames, types, perms, Info titles."""
from __future__ import annotations

import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PLUGINS = ROOT / "plugins"

# Longest-first so FarmHazyavaBottle wins over FarmHazyava / Farm
RENAMES: list[tuple[str, str]] = [
    ("FarmHazyavaBottle", "HazyavaBottle"),
    ("FarmHazyavaCap", "HazyavaCap"),
    ("FarmHazyavaShop", "HazyavaShop"),
    ("FarmHazyavaSoda", "HazyavaSoda"),
    ("FarmAdmCreative", "AdmCreative"),
    ("FarmAdmCombat", "AdmCombat"),
    ("FarmAdmTool", "AdmTool"),
    ("FarmBowRockets", "BowRockets"),
    ("FarmAntiradSyringe", "AntiradSyringe"),
    ("FarmBlueprintFlux", "BlueprintFlux"),
    ("FarmCraftMenu", "CraftMenu"),
    ("FarmGoldNugget", "GoldNugget"),
    ("FarmGatherRates", "GatherRates"),
    ("FarmLootRates", "LootRates"),
    ("FarmRecyclerTypes", "RecyclerTypes"),
    ("FarmSaltpeter", "Saltpeter"),
    ("FarmWeaponModes", "WeaponModes"),
    ("FarmM16Modes", "M16Modes"),
    ("FarmUziAuto", "UziAuto"),
    ("FarmStacks", "Stacks"),
]

PERM_MAP = [
    ("farmhazyavabottle", "hazyavabottle"),
    ("farmhazyavacap", "hazyavacap"),
    ("farmhazyavasoda", "hazyavasoda"),
    ("farmhazyavashop", "hazyavashop"),
    ("farmbowrockets", "bowrockets"),
    ("farmantiradsyringe", "antiradsyringe"),
    ("farmblueprintflux", "blueprintflux"),
    ("farmcraftmenu", "craftmenu"),
    ("farmgoldnugget", "goldnugget"),
    ("farmgatherrates", "gatherrates"),
    ("farmlootrates", "lootrates"),
    ("farmrecyclertypes", "recyclertypes"),
    ("farmsaltpeter", "saltpeter"),
    ("farmweaponmodes", "weaponmodes"),
    ("farmm16modes", "m16modes"),
    ("farmuziauto", "uziauto"),
    ("farmstacks", "stacks"),
    ("farmadmtool", "admtool"),
    ("farmadmcombat", "admcombat"),
    ("farmadmcreative", "admcreative"),
]


def rewrite_text(text: str, *, plugin_cs: bool = False) -> str:
    for old, new in RENAMES:
        text = text.replace(old, new)
    if plugin_cs:
        text = text.replace('"FarmKibitka"', '"Hazyava"')
        text = re.sub(r'\[Info\("Farm ', '[Info("', text)
        text = text.replace("(FarmMode)", "(Mode)")
        text = text.replace(" (FarmMode)", " (Mode)")
        text = text.replace("farm.hazyava", "hazyava")
    for old, new in PERM_MAP:
        text = text.replace(old, new)
    return text


def rename_plugin_files() -> list[tuple[Path, Path]]:
    moved: list[tuple[Path, Path]] = []
    for path in sorted(PLUGINS.rglob("Farm*.cs"), key=lambda p: -len(p.name)):
        new_name = path.name[4:] if path.name.startswith("Farm") else path.name
        dest = path.with_name(new_name)
        raw = path.read_text(encoding="utf-8")
        dest.write_text(rewrite_text(raw, plugin_cs=True), encoding="utf-8")
        if dest.resolve() != path.resolve():
            path.unlink()
        moved.append((path, dest))
        print(f"OK  {path.relative_to(ROOT)} -> {dest.relative_to(ROOT)}")
    return moved


def rewrite_tree(root: Path, patterns: tuple[str, ...]) -> None:
    for pat in patterns:
        for path in root.rglob(pat):
            if "node_modules" in path.parts or "server\\runtime" in str(path) or "server/runtime" in path.as_posix():
                continue
            if path.name == "strip-farm-prefix.py":
                continue
            try:
                text = path.read_text(encoding="utf-8")
            except (UnicodeDecodeError, OSError):
                continue
            new = rewrite_text(text)
            # Also strip Farm from markdown backticks listing
            if new != text:
                path.write_text(new, encoding="utf-8")
                print(f"EDIT {path.relative_to(ROOT)}")


def update_manifest() -> None:
    man = PLUGINS / "organizer" / "manifest.json"
    data = json.loads(man.read_text(encoding="utf-8"))
    cats = data.get("categories", {})
    for key, files in list(cats.items()):
        cats[key] = [
            (f[4:] if isinstance(f, str) and f.startswith("Farm") else f) for f in (files or [])
        ]
    man.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print("OK  plugins/organizer/manifest.json")


def main() -> None:
    rename_plugin_files()
    update_manifest()
    rewrite_tree(ROOT / "plugins", ("*.md", "*.json"))
    rewrite_tree(ROOT / "docs", ("*.md",))
    rewrite_tree(ROOT / "deploy", ("*.md", "*.ps1", "*.sh", "*.js"))
    # data example names
    for p in (ROOT / "server").rglob("FarmCraftMenu*"):
        if "runtime" in p.parts and p.suffix == ".cs":
            continue
        if p.name.startswith("Farm"):
            dest = p.with_name(p.name[4:])
            if p.is_file() and "runtime" not in p.parts:
                text = rewrite_text(p.read_text(encoding="utf-8")) if p.suffix in {".json", ".md", ".example"} else None
                if text is not None:
                    dest.write_text(text, encoding="utf-8")
                    p.unlink()
                    print(f"OK  data {p.name} -> {dest.name}")


if __name__ == "__main__":
    main()
