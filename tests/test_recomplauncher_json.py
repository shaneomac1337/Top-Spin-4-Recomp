"""recomplauncher.json must match the settings, folders and commands the game and the Launcher use."""

import json
import re
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "scripts"))

import recomplauncher_json as rl  # noqa: E402

CORE = rl.ROOT / "launcher/src/Launcher.Core"


@pytest.fixture(scope="module")
def data():
    return json.loads(rl.OUTPUT.read_text(encoding="utf-8"))


def source(name):
    return (CORE / name).read_text(encoding="utf-8")


def constant(text, name):
    return re.search(rf'\b{name} = ("?)([^",;]+)\1[,;]', text).group(2)


def test_the_committed_file_is_current():
    assert rl.OUTPUT.read_text(encoding="utf-8") == rl.text(), "run python scripts/recomplauncher_json.py"


def test_every_setting_has_choices_and_a_default_among_them(data):
    for row in data["settings"]:
        if "bindings" in row:
            assert set(row["defaults"]) == {action["key"] for action in row["bindings"]["actions"]}
            continue
        assert row["defaults"] in [choice["set"] for choice in row["choices"]], row["id"]


def test_every_setting_of_the_game_is_on_the_page_or_left_out_on_purpose(data):
    shown = {key for row in data["settings"] for key in row["defaults"]}
    schema = json.loads(rl.SCHEMA.read_text(encoding="utf-8"))
    assert shown == {setting["key"] for setting in schema["settings"]} - rl.LEFT_OUT


def test_values_that_fit_no_preset_show_as_custom(data):
    # RecompLauncher shows the first match, so the choice that sets nothing has to be the last one.
    preset = next(row for row in data["settings"] if row["id"] == rl.PRESETS)
    assert [choice["label"] for choice in preset["choices"] if not choice["set"]] == ["Custom"]
    assert preset["choices"][-1]["label"] == "Custom"


def test_choices_are_quoted_and_switches_are_bare(data):
    # One bare word would make the whole Settings file unreadable, and the game would start on defaults.
    for row in data["settings"]:
        for choice in row.get("choices", []):
            for value in choice["set"].values():
                assert value in ("true", "false") or re.fullmatch(r'"[\w:]+"', value), row["id"]


def test_the_setup_markers_and_folders_are_the_launchers(data):
    marker = constant(source("PreparedFolder.cs"), "MarkerFileName")
    preparation = source("Preparation.cs")
    folders = [constant(preparation, name) for name in ("GameDataFolderName", "UpdateDataFolderName")]
    assert data["prepare"]["done"] == [f"{{install}}/{folder}/{marker}" for folder in folders]
    user_data = constant(source("UserDirectories.cs"), "UserDataFolderName")
    settings_file = constant(source("SettingsFile.cs"), "FileName")
    assert data["config"][0]["file"] == [{"path": f"{{install}}/{user_data}/{settings_file}"}]
    title_id = re.search(r"TitleId = 0x(\w+)", source("ReferenceBuild.cs")).group(1)
    assert data["inputs"][0]["check"]["ids"] == [title_id]
    assert data["saves"][0] == f"{{install}}/{user_data}/{title_id}"
    cache = constant(preparation, "ShaderCacheFolderName")
    assert [action["clear"] for action in data["actions"] if "clear" in action] == [f"files/{cache}"]


def test_the_inputs_and_options_are_the_launchers(data):
    setup = source("EasySetup.cs")
    options = source("LauncherOptions.cs")
    assert [entry["id"] for entry in data["inputs"]] == [constant(setup, "GameInput"), constant(setup, "TitleUpdateInput")]
    for argument in data["prepare"]["args"] + data["start"]["args"]:
        assert f'"{argument.split("=")[0]}"' in options


def test_every_exit_code_of_the_launcher_is_explained(data):
    codes = re.findall(r"\w+ExitCode = (\d+)", source("EasySetup.cs"))
    assert len(codes) == 6
    assert set(codes) == set(data["exit_codes"])
    # 3, 5 and 9 are what crashes look like, and Proton keeps only 8 bits.
    assert all(10 <= int(code) <= 125 for code in codes)
