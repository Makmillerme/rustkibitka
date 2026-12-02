#!/usr/bin/env python3
"""One-shot: FarmWeaponModes.cs -> FarmUziAuto.cs + FarmM16Modes.cs"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "plugins" / "weapons" / "FarmWeaponModes.cs"

def transform(text: str, class_name: str, info_title: str, desc: str, version: str, kind: str) -> str:
    t = text
    t = t.replace("class FarmWeaponModes", f"class {class_name}")
    t = t.replace("private static FarmWeaponModes _plugin", f"private static {class_name} _plugin")
    t = t.replace(
        '[Info("Farm Weapon Modes", "FarmKibitka", "2.8.1")]',
        f'[Info("{info_title}", "FarmKibitka", "{version}")]',
    )
    t = t.replace(
        '[Description("Uzi unfolded auto; M16 Burst↔Auto.")]',
        f'[Description("{desc}")]',
    )
    t = t.replace("FarmWeaponModes.Dots", f"{class_name}.Dots")
    t = t.replace("FarmWeaponModesSimulator", f"{class_name}Simulator")
    t = t.replace(
        'ReadObject<StoredModesData>("FarmWeaponModes")',
        f'ReadObject<StoredModesData>("{class_name}")',
    )
    t = t.replace('WriteObject("FarmWeaponModes"', f'WriteObject("{class_name}"')
    t = t.replace("FarmWeaponModes v2.8.1", f"{class_name} v{version}")
    t = t.replace('"FarmWeaponModes\n"', f'"{class_name}\n"')

    needle = "_config.NotifyModeChange = false;\n            SaveConfig();"
    if kind == "uzi":
        insert = (
            "_config.NotifyModeChange = false;\n"
            "            _config.M16A2FireModes = false;\n"
            "            _config.UziUnfoldedFullAuto = true;\n"
            "            SaveConfig();"
        )
    else:
        insert = (
            "_config.NotifyModeChange = false;\n"
            "            _config.UziUnfoldedFullAuto = false;\n"
            "            _config.M16A2FireModes = true;\n"
            "            SaveConfig();"
        )
    if needle not in t:
        raise SystemExit("LoadConfig SaveConfig needle not found")
    t = t.replace(needle, insert, 1)
    return t

def main() -> None:
    src = SRC.read_text(encoding="utf-8")
    uzi = transform(
        src,
        "FarmUziAuto",
        "Farm Uzi Auto",
        "Uzi unfolded stock → server full-auto.",
        "1.0.0",
        "uzi",
    )
    m16 = transform(
        src,
        "FarmM16Modes",
        "Farm M16 Modes",
        "M16A2 Burst↔Auto (LR cadence/FX).",
        "1.0.0",
        "m16",
    )
    (ROOT / "plugins" / "weapons" / "FarmUziAuto.cs").write_text(uzi, encoding="utf-8")
    (ROOT / "plugins" / "weapons" / "FarmM16Modes.cs").write_text(m16, encoding="utf-8")
    SRC.unlink()
    print("OK: FarmUziAuto.cs + FarmM16Modes.cs; removed FarmWeaponModes.cs")

if __name__ == "__main__":
    main()
