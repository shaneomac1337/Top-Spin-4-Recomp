<p align="center">
  <img src="docs/images/banner.jpg" alt="Top Spin 4 Recomp: an unofficial PC port of the Xbox 360 game, statically recompiled to native x86-64 with a Vulkan renderer" width="100%">
</p>

An unofficial Windows version of Top Spin 4 (Xbox 360, 2011). The game's PowerPC code is
translated ahead of time to native x86-64 with [ReXGlue](https://github.com/rexglue/rexglue-sdk),
and a Vulkan renderer draws the game's own Direct3D 9 calls. It's not an emulator you load a
disc into. The game runs as a normal Windows program, and the Launcher copies the game files
from your disc image once.

**This repository and its releases contain no game files.** You need your own Top Spin 4 disc
image and Title Update 1, both dumped from your own Xbox 360. The Launcher checks both and
refuses anything else.

**[Download the latest release](../../releases/latest)** · [What works](#what-works) ·
[Play it](#play-it) · [Help](HELP.md) · [FAQ](#faq) · [Build from source](#build-from-source)

## What works

| | |
| --- | --- |
| Played and working | Exhibition singles and doubles, Career from the Player Creator on, Top Spin Academy, King of the Court, local multiplayer, saves |
| My hardware | Windows 11 with an AMD Radeon RX 7900 XT |
| Also played | Steam Deck through Proton, Intel HD Graphics 520 (Exhibition, slow) |
| Not tested yet | NVIDIA GPUs, other Intel GPUs, Windows 10 |
| Can't run yet | Intel GPUs without the Vulkan feature `shaderInt64`, such as 11th-gen integrated graphics. If the PC also has an NVIDIA or AMD card, the game uses that |
| Not supported | Online multiplayer. Player Match and World Tour say they're unavailable |

It runs at the game's original 60 fps. Anything not in the table can still crash. If it does,
open an [issue](../../issues/new) and attach the crash report or the log.

<table>
  <tr>
    <td width="50%"><img src="docs/images/shot-match.jpg" alt="Roger Federer serving to Gilles Simon on the Australian Open court in King of the Court"></td>
    <td width="50%"><img src="docs/images/shot-select.jpg" alt="Exhibition player select: Roger Federer against Rafael Nadal"></td>
  </tr>
  <tr>
    <td><img src="docs/images/shot-creator.jpg" alt="The Player Creator at the start of a career"></td>
    <td><img src="docs/images/shot-academy.jpg" alt="The Top Spin Academy lesson menu over the Academy grounds"></td>
  </tr>
</table>

### Known issues

- Now and then a few shadows on a player flicker for a moment. It's mostly hard to notice, and I'll fix it in a later version.

## What the PC version adds

### The renderer

The game draws with Native: its Direct3D 9 calls go to Vulkan instead of an emulated Xbox 360
GPU. Classic, which emulates the console's GPU the way Xenia does, is no longer a player option.
I keep it only as the reference I check Native against.

### Graphics presets

| Preset | What it sets |
| --- | --- |
| Original | The Xbox 360 look: the console's 1280x720, its own texture filtering |
| Default | What a new install starts on: Resolution scale Auto, 16x anisotropic filtering, the white flash after loading screens fixed |
| Enhanced | Default plus 4x MSAA |

Resolution scale Auto draws the game at the smallest multiple of 1280x720 that covers your
window, then filters it down to the window. You can also set each one yourself: Resolution
scale 1x to 3x, MSAA up to 8x, anisotropic filtering up to 16x, and CAS sharpening.

#### Next to the Xbox 360

<table>
  <tr>
    <th width="50%">Original (the Xbox 360's 720p)</th>
    <th width="50%">PC, highest settings</th>
  </tr>
  <tr>
    <td><img src="docs/images/compare-match-original-zoom.png" alt="The far player and a line judge on the Xbox 360, zoomed in: soft, blocky edges and blurred board text"></td>
    <td><img src="docs/images/compare-match-pc-zoom.png" alt="The same detail on PC: sharp edges and readable board text"></td>
  </tr>
  <tr>
    <td><img src="docs/images/compare-match-original.jpg" alt="A match on the Australian Open court, Xbox 360 look"></td>
    <td><img src="docs/images/compare-match-pc.jpg" alt="The same match, PC on the highest settings"></td>
  </tr>
  <tr>
    <td><img src="docs/images/compare-creator-original-zoom.png" alt="A new player's face in the Player Creator on the Xbox 360, zoomed in: soft, blocky edges"></td>
    <td><img src="docs/images/compare-creator-pc-zoom.png" alt="The same face on PC, zoomed in: sharp eyes and visible skin texture"></td>
  </tr>
  <tr>
    <td><img src="docs/images/compare-creator-original.jpg" alt="The Player Creator, Xbox 360 look"></td>
    <td><img src="docs/images/compare-creator-pc.jpg" alt="The Player Creator, PC on the highest settings"></td>
  </tr>
</table>

<sub>A scripted Exhibition match and the start of a Career, each played twice in a 2560x1440
window, nobody touching a controller.
Original is the console's 1280x720 picture from the Classic renderer, scaled up the way a
1440p screen shows it. PC is every image setting at its highest: Resolution scale 3x filtered
down to the window, 8x MSAA, 16x anisotropic filtering and CAS sharpening High. In each pair
the top image is a 200 % detail of the one below, every pixel drawn as a 2x2 block.</sub>

### 16:10 screens

The game is 16:9. On a 16:10 screen (1920x1200, a Steam Deck) the picture fills the screen: you
see more of the court above and below, and nothing is stretched. Movies keep their black bars. Set
Aspect ratio to 16:9 for the original picture with a bar above and below.

### 60 fps cutscenes

On the Xbox 360 the match intro, the close-ups between points, replays and changeovers run at
30 fps. Turn on 60 fps cutscenes and they run at 60, still at their original speed. It's off
by default.

### Achievements

Achievements unlock like on the console. You get an "Achievement unlocked" notice at the
bottom of the screen, and the Launcher's Achievements page shows what you've earned and when.

### Settings inside the game

Choose PC SETTINGS in the main menu, press F4, or hold Back and Start, and the Settings page
opens over the game. You can remap every controller button and keyboard key there, and play
with keyboard and mouse as their own controller. The Launcher and the game share one
Settings file.

### The Launcher

<table>
  <tr>
    <td width="50%"><img src="docs/images/launcher-home.jpg" alt="The Launcher's home screen with the disc's art and the Play button"></td>
    <td width="50%"><img src="docs/images/launcher-setup.jpg" alt="The Launcher's setup page asking for the disc image and Title Update 1"></td>
  </tr>
  <tr>
    <td><img src="docs/images/launcher-settings.jpg" alt="The Launcher's Settings page on the Graphics tab"></td>
    <td><img src="docs/images/launcher-achievements.jpg" alt="The Launcher's Achievements page with earned achievements first"></td>
  </tr>
</table>

First time, the Launcher checks your disc image and Title Update 1, copies the game files and
builds the shaders. After that it's just Play. It's also where you set your gamertag (the
game says "User" otherwise), make a Desktop shortcut, and find Safe start, which runs one
session on the original settings when the game won't start. A controller works everywhere in
it.

When there's a new version, the Launcher shows it above Play with what changed, and installs it
when you choose Update now. Your game files, saves and settings stay. To find out, it asks GitHub for
the latest release when it starts; you can turn that off under Settings, Updates.

## Play it

You need:

- Windows 10 or 11, 64-bit, and a GPU with Vulkan
- About 6 GB of free space
- Your own Top Spin 4 disc image (`.iso`). Only the disc with media ID `60819732` works.
- Title Update 1 from your own console

Then:

1. Download the zip from the [latest release](../../releases/latest).
2. Extract it somewhere you can write to, like Documents or a games drive. Not Program Files.
3. Start `topspin4-launcher.exe`. If SmartScreen warns you, choose More info, then Run anyway.
4. Pick your disc image and Title Update 1, and wait for setup to finish.
5. Press Play.

Updating from 1.0.6 or older? Extract the new zip to a new folder next to the old one and start
the Launcher there: it offers to take over your game, saves and settings, without the disc image.
From 1.1.0 on, the Launcher updates itself.

Your saves and settings stay in that folder too. How to dump the disc and where to find
Title Update 1 on your console is in [HELP.md](HELP.md).

## If something is off

| | |
| --- | --- |
| The game won't start | Use Safe start in the Launcher, under "Trouble starting?" |
| It crashed | The Launcher comes back with Open crash report. Attach it to an issue |
| The graphics look wrong | Open an issue and attach the newest log |
| Anything else | Open logs in the Launcher and attach the newest log to an issue |

There's more in [HELP.md](HELP.md). It's the same file the Launcher's Help button opens.

## FAQ

**Is this an emulator?**
No. The game's code is translated to native code once, ahead of time, and runs as a Windows
program. The Classic renderer emulates the console's GPU, but the game itself isn't emulated.

**Is this piracy?**
No game code or data is in this repository or its releases. The port only runs with a disc
image and update you dumped from your own Xbox 360, and the Launcher checks them. I won't link
to any download, so please don't ask for ISOs in the issues.

**How is it different from Xenia?**
Xenia emulates the whole console and translates the game's code while it runs. Here the code
is translated once, ahead of time, and the Native renderer draws the game's Direct3D 9 calls
with Vulkan directly. Xenia's code still matters a lot: ReXGlue's runtime and the Classic
renderer come from it, and I compare the port against Xenia Edge.

**Why do I need Title Update 1?**
The port is built on the game's final version: the disc's code with Title Update 1's patches
applied. Without the update it doesn't run.

**Does it run on Steam Deck or Linux?**
It runs through Proton (tested with GE-Proton11-7), with some frame drops.

If you play with a gamepad on KDE and the screen locks, start the Launcher through
`kde-inhibit`, for example with [umu-launcher](https://github.com/Open-Wine-Components/umu-launcher):

```bash
kde-inhibit --power --screenSaver umu-run ./topspin4-launcher.exe
```

**Was AI used?**
Yes, a lot. I'm a software engineer, and most of the code and the docs were written with
Claude Code, an AI coding agent. I steered the work, played and tested every change, and
decided what ships. The measurements, investigations and decisions are written down in
[`docs/`](docs), so anyone can check them.

## Build from source

This part is for developers. To play, you only need the release zip.

You need Visual Studio 2026 Build Tools (Desktop development with C++, which brings CMake,
Ninja and the Windows SDK), [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell-on-windows),
Python 3 and Git. Then, in PowerShell 7:

```powershell
# Pinned toolchains, ReXGlue and XenosRecomp, with this project's patches
pwsh ./scripts/bootstrap.ps1

# The setup tool, then your disc image and Title Update 1 into gamedata/ and updatedata/
pwsh ./scripts/build.ps1 -Action Launcher
out/launcher/publish/topspin4-setup.exe --disc "Top Spin 4.iso" --tu TU_1A5822P_000000C000000.0000000000083 --cache .

# Translate the three Modules to C++, then build the game and the Launcher
pwsh ./scripts/build.ps1 -Action Codegen
pwsh ./scripts/build.ps1 -Action Build

# After changing a setting: recomplauncher.json, from the game's own list
out/build/win-amd64-relwithdebinfo/topspin4.exe --print-settings-schema > data/settings-schema.json
python scripts/recomplauncher_json.py

# The player zip
pwsh ./scripts/build-xenosrecomp.ps1
pwsh ./scripts/package.ps1
```

Codegen only takes the known Modules and their Title Update 1 patches, checked by SHA-256
(`scripts/build.ps1`). `package.ps1` refuses to pack anything that looks like game data.

<details>
<summary>Building the Windows version on Linux</summary>

The same scripts build the same Windows version on Linux; there is no native Linux version. You
need PowerShell 7, CMake, Ninja, Python 3, Git, and a Windows drive with Visual Studio 2026 Build
Tools, mounted read-only: `bootstrap.ps1` copies the Windows SDK and MSVC files from it. On
Arch, LLVM's linker also needs the `libxml2-legacy` package.

```bash
pwsh scripts/bootstrap.ps1 -WindowsDrive /mnt/windows
pwsh scripts/build.ps1 -Action Launcher
```

Codegen needs your disc's files in `gamedata/` and Title Update 1 in `updatedata/`, as above.
`topspin4-setup.exe` is a Windows program: run it through Wine or Proton, or copy both folders from
a Windows checkout. Then:

```bash
pwsh scripts/build.ps1 -Action Codegen
pwsh scripts/build.ps1 -Action Build
```

`build-xenosrecomp.ps1`, `package.ps1` and `build.ps1 -Action Check` work too. `Check` also needs
[uv](https://docs.astral.sh/uv/), [umu-launcher](https://github.com/Open-Wine-Components/umu-launcher)
and a [GE-Proton](https://github.com/GloriousEggroll/proton-ge-custom/releases) release unpacked in
`.tools/proton/`. `smoke.ps1` and the scene runner still need Windows.

</details>

<details>
<summary>Checks and scene runs</summary>

```powershell
# Every test that needs no game data: pytest, the host unit tests, the Launcher's tests
pwsh ./scripts/build.ps1 -Action Check

# A short headless start of the game, with a report of crashes and stalls
pwsh ./scripts/smoke.ps1

# A scripted scene from tests/scenes, played on Classic and then Native, frame for frame
python scripts/scene_runner.py tests/scenes/exhibition-match.toml --native 1
```

These runs are headless and hidden, so no game window pops up.

</details>

## How it works

1. The Launcher reads the disc image and Title Update 1 and copies out the game files.
2. ReXGlue translates the PowerPC code of the game's three Modules (`default.xex`,
   `Loader_DLL.xex`, `Swing_DLL.xex`), with Title Update 1's patches applied, to C++.
   `topspin4_manifest.toml` lists what its automatic pass misses.
3. The generated code links against the ReXGlue runtime: the Xbox 360 kernel, audio, input and
   a Vulkan GPU backend derived from [Xenia](https://github.com/xenia-project/xenia).
4. The Native renderer in `src/native` hooks the game's Direct3D 9 and draws with Vulkan, with
   shaders converted by a patched [XenosRecomp](https://github.com/hedge-dev/XenosRecomp).
5. `patches/` holds my changes to the runtime and the shader converter. Bootstrap applies them.

The design decisions are in [`docs/adr`](docs/adr) and the investigations in
[`docs/research`](docs/research).

## Credits

- [ReXGlue](https://github.com/rexglue/rexglue-sdk), the recompiler and runtime this port is built on
- [Xenia](https://github.com/xenia-project/xenia), where ReXGlue's runtime and GPU backend come from,
  and [Xenia Edge](https://github.com/has207/xenia-edge), the reference I check the port against
- [XenosRecomp](https://github.com/hedge-dev/XenosRecomp) by hedge-dev, the shader converter
- [WWE All Stars Recomp](https://github.com/shaneomac1337/WWE-AllStars-Recomp), my earlier port,
  where the Launcher, the settings and the scripts started
- AMD FidelityFX CAS, for sharpening
- Anton and Barlow Condensed (SIL Open Font License), the Launcher's fonts

## Legal

This repository contains no game code or data. The build generates the code from a disc image
you own. Don't share the `gamedata` or `updatedata` folders, a disc image or the update.
The screenshots in [`docs/images`](docs/images) are of the port running
([ADR-0012](docs/adr/0012-readme-screenshots.md)).

The port's own code is licensed under the [GNU General Public License v3.0](LICENSE). You may share
builds and changes, but only together with their full source under the same license. The license
covers the code in this repository, not Top Spin 4: the code the build generates from your disc,
the game data and the update belong to 2K, and nothing here lets you share them. Third-party parts
keep their own licenses: ReXGlue and Xenia (BSD), XenosRecomp (MIT) and the Launcher's fonts
(SIL Open Font License).
