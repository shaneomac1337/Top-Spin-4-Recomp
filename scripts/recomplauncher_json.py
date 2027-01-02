#!/usr/bin/env python3
"""Writes recomplauncher.json, which RecompLauncher reads to set the game up and show its settings.

    python scripts/recomplauncher_json.py           # write it
    python scripts/recomplauncher_json.py --check   # exit 1 when it is out of date

The settings come from data/settings-schema.json, the output of `topspin4.exe --print-settings-schema`.
A host test fails when that file no longer matches the game's settings. Adapted from WWE All Stars'
script (ADR-0004). The format: https://recomplauncher.com/schema/recomplauncher.json
"""

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCHEMA = ROOT / "data/settings-schema.json"
OUTPUT = ROOT / "recomplauncher.json"

PRESETS = "graphics_preset"
# The page's rows, top to bottom: (heading, settings a player often changes, the rest). The rest sits
# behind Show Advanced Options. A setting missing here and in LEFT_OUT stops the script; the pad and
# keyboard bindings are added by kind.
PAGE = [
    ("Graphics", [PRESETS, "ts4_resolution_scale", "ts4_aspect_ratio", "ts4_cutaways_60"],
     ["ts4_msaa", "ts4_anisotropic_filtering", "ts4_sharpening", "ts4_fix_glitches"]),
    ("Profile", ["ts4_language"], []),
    ("Controls", ["mnk_mode"], ["mnk_mouse"]),
]
LEFT_OUT = {
    "ts4_renderer",   # players no longer choose it: Classic is for comparing
    "ts4_gamertag",   # free text, which RecompLauncher's page has no field for: our Launcher or F4 in game
}

# The page wants one short sentence; the game's own help has room for more.
HELP = {
    PRESETS: "Default suits most PCs and the Steam Deck. Enhanced has smoother edges, Original looks like the Xbox 360.",
    "ts4_resolution_scale": "How sharp the picture is. Auto fits your screen; 3x needs a strong graphics card.",
    "ts4_aspect_ratio": "Auto fills a 16:10 screen, like the Steam Deck's, with more of the court. 16:9 keeps black bars.",
    "ts4_cutaways_60": "Match intros, close-ups and replays at 60 fps instead of the Xbox 360's 30.",
    "ts4_msaa": "Smooths the edges of players and court lines. Higher needs a stronger graphics card.",
    "ts4_anisotropic_filtering": "Keeps the court lines and banners sharp at an angle.",
    "ts4_sharpening": "Sharpens the final picture.",
    "ts4_fix_glitches": "Removes glitches the Xbox 360 game has too, like the white flash after a loading screen.",
    "mnk_mode": "Play with the keyboard. A controller still works too.",
    "mnk_mouse": "The mouse moves the right stick.",
    "ts4_language": "The language of the game's menus and other text.",
}

# RecompLauncher's name for a key, to the game's (.tools/rexglue-source/src/ui/keybinds.cpp).
KEY_NAMES = {
    "Ctrl": "Control", "Page Up": "PageUp", "Page Down": "PageDown", "Backquote": "Backtick", "Equal": "Plus",
    "BracketLeft": "LBracket", "BracketRight": "RBracket", "Mouse Left": "LMB", "Mouse Right": "RMB",
    "Mouse Middle": "MMB", **{f"Numpad {n}": f"Numpad{n}" for n in range(10)}, "NumpadAdd": "NumpadPlus",
    "NumpadSubtract": "NumpadMinus", "NumpadMultiply": "NumpadStar", "NumpadDivide": "NumpadSlash",
}


def title_case(label):
    # RecompLauncher's own rows are written this way.
    return re.sub(r"\b(?!fps\b|to\b|and\b)[a-z]", lambda first: first.group().upper(), label)


def literal(setting, value):
    """The value as the settings file holds it: TomlLiteral in src/settings/registry.h."""
    return value if setting["kind"] == "bool" else json.dumps(value)


def choices(setting):
    if setting["kind"] == "bool":
        return [("Off", "false"), ("On", "true")]
    return [(title_case(label), value) for label, value in zip(setting["choice_labels"], setting["choices"], strict=True)]


def row(setting, group, advanced, label=None, help=None):
    key = setting["key"]
    out = {"id": key, "label": label or title_case(setting["label"]), "help": help or HELP[key], "group": group,
           "choices": [{"label": name, "set": {key: literal(setting, value)}} for name, value in choices(setting)],
           "defaults": {key: literal(setting, setting["default"])}}
    if advanced:
        out["advanced"] = True
    return out


def preset_row(schema, by_key, group):
    members = schema["presets"][0]["values"]
    return {"id": PRESETS, "label": title_case(schema["preset_label"]), "help": HELP[PRESETS], "group": group,
            "choices": [{"label": preset["label"],
                         "set": {key: literal(by_key[key], value) for key, value in preset["values"].items()}}
                        for preset in schema["presets"]]
            # RecompLauncher shows the first choice that matches, and the default when none does. This one sets
            # nothing, so it shows when the values fit no preset, as in our Launcher.
            + [{"label": "Custom", "set": {}}],
            "defaults": {key: literal(by_key[key], by_key[key]["default"]) for key in members}}


def key_bindings(keys):
    return {
        "id": "keys", "label": "Keyboard Keys", "group": "Controls", "advanced": True,
        "help": "The keys for each controller button.",
        "when": {"mnk_mode": "true"},
        "bindings": {"separator": ",", "max": 3, "names": KEY_NAMES,
                     "actions": [{"label": title_case(key["binding"]["action"]), "key": key["key"]} for key in keys]},
        "defaults": {key["key"]: key["default"] for key in keys},
    }


def settings(schema):
    bound = {"pad": [], "keyboard": []}
    by_key = {}
    for setting in schema["settings"]:
        if setting["binding"]:
            bound[setting["binding"]["device"]].append(setting)
        else:
            by_key[setting["key"]] = setting
    placed = {key for _, often, rest in PAGE for key in often + rest}
    if missing := set(by_key) - placed - LEFT_OUT:
        sys.exit(f"New settings: put {', '.join(sorted(missing))} in PAGE or LEFT_OUT")
    rows = []
    for group, often, rest in PAGE:
        for key in often + rest:
            rows.append(preset_row(schema, by_key, group) if key == PRESETS else row(by_key[key], group, key in rest))
            if key == "mnk_mouse":
                rows[-1]["when"] = {"mnk_mode": "true"}
    rows.append(key_bindings(bound["keyboard"]))
    for setting in bound["pad"]:
        button = title_case(setting["binding"]["action"])
        rows.append(row(setting, "Controller Buttons", True, label=button,
                        help=f"What {button} on your controller does."))
    return rows


def manifest(schema):
    launcher = ["topspin4-launcher.exe"]
    return {
        "$schema": "https://recomplauncher.com/schema/recomplauncher.json",
        "format": 1,
        "name": "Top Spin 4 Recomp",
        "repo": "shaneomac1337/Top-Spin-4-Recomp",
        "inputs": [
            {
                "id": "game",
                "role": "game",
                "label": "Top Spin 4 disc (.iso)",
                "help": "The Xbox 360 game, dumped from your own disc.",
                "formats": [{"type": "file", "extensions": ["iso"]}],
                "check": {"ids": ["54540859"]},
            },
            {
                "id": "update",
                "role": "update",
                "label": "Title Update 1",
                "help": "The free update from your own console: TU_1A5822P_000000C000000.0000000000083, with no "
                        "extension.",
                "formats": [{"type": "file"}],
            },
        ],
        "prepare": {
            "program": launcher,
            # The flag and its file are one argument: a file that isn't given leaves the whole of it out.
            "args": ["--setup", "--iso={input:game}", "--title-update={input:update}"],
            "label": "Copying your game and preparing its graphics",
            "done": ["{install}/gamedata/.topspin4-prepared", "{install}/updatedata/.topspin4-prepared"],
            "keeps_copy": True,
        },
        "start": {"program": launcher, "args": ["--play"], "opens": "game"},
        "config": [{"id": "main", "format": "toml", "file": [{"path": "{install}/userdata/topspin4.settings.toml"}]}],
        "settings": settings(schema),
        # Saves are under the title ID. New entries go at the end.
        "saves": [
            "{install}/userdata/54540859",
            "{install}/userdata/achievements",
            "{install}/userdata/topspin4.settings.toml",
        ],
        "folders": {
            "game": [{"path": "{install}/gamedata"}],
            "logs": [{"path": "{install}/logs"}],
            "files": [{"path": "{install}"}],
        },
        "actions": [
            {"id": "logs", "label": "Open Logs Folder", "open": "logs"},
            {"id": "repair", "label": "Prepared Graphics", "clear": "files/cache",
             "help": "Clear these if the picture is wrong or the game stutters. The next start takes a few minutes longer."},
            {"id": "files", "label": "Open Game Folder", "open": "files",
             "help": "To change your gamertag, start topspin4-launcher.exe here. It is under Settings, Profile."},
        ],
        "exit_codes": {
            "10": "The game could not be started. Press Play again, or set it up again from its page.",
            "20": "The game files are missing or incomplete. Set the game up again from its page.",
            "21": "The game is already running. Close it first, then press Play.",
            "22": "Your graphics card or its driver stopped working during the game. Update the driver, then play again.",
            "23": "The game could not start its graphics. It needs a graphics card with Vulkan 1.3 and an up-to-date driver.",
            "24": "The game's shaders could not be prepared. Free some disk space, then press Play again.",
        },
        "system": {
            "windows": {"version": "10", "graphics": {"vulkan": "1.3"}},
            "minimum": {
                "os": "Windows 10 or 11, 64-bit",
                "gpu": "A graphics card with Vulkan 1.3 and an up-to-date driver",
                "storage": "8 GB",
            },
            "notes": "A controller is recommended; the keyboard works too.",
        },
    }


def text():
    schema = json.loads(SCHEMA.read_text(encoding="utf-8"))
    return json.dumps(manifest(schema), indent=2, ensure_ascii=False) + "\n"


def main():
    if "--check" in sys.argv[1:]:
        current = OUTPUT.read_text(encoding="utf-8") if OUTPUT.exists() else ""
        if current != text():
            sys.exit("recomplauncher.json is out of date: run python scripts/recomplauncher_json.py")
        return
    OUTPUT.write_text(text(), encoding="utf-8", newline="\n")
    print(f"Wrote {OUTPUT}")


if __name__ == "__main__":
    main()
