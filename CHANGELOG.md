# Changelog

All notable changes to this project are recorded here, in the [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) format.

## [Unreleased]

## [1.1.1] - 2027-01-02

### Added

- A Language setting: English, German, French, Spanish and Italian, the languages on the disc. It is under Settings, Profile, in the Launcher and in the game, and in RecompLauncher, and takes effect at the next start. The Launcher and the in-game settings page themselves stay in English (issue #12).

### Fixed

- In German, French, Spanish and Italian, Xbox LIVE in the main menu still offered a sign-in that cannot work. It now says that online features are not available yet, as in English.
- In the Launcher, leaving the gamertag box with Tab or a controller after typing a new name lost your place on the page.

## [1.1.0] - 2027-01-02

### Added

- The Launcher updates itself. It looks for a new version when it starts, shows what changed, and installs it when you choose Update now. The download is checked against the SHA-256 GitHub lists, your game files, saves and settings stay, and if the swap fails the old version is put back. Nothing is installed without you, and the check can be turned off under Settings, Updates.
- Setup takes over an older install: start the new version's Launcher next to the old folder, and it offers to bring your game, saves and settings along, without the disc image.
- RecompLauncher can set the game up, start it straight, show its settings and key bindings, and back up your saves, through the new `recomplauncher.json`. The gamertag is still set in this Launcher.
- `topspin4-launcher.exe --setup --iso=<file> --title-update=<file>` sets the game up without a window, and `--play` starts the game straight away.

### Changed

- With a controller, long pages scroll as you move down, so every button and all the text can be reached.

### Fixed

- A rare crash just after the title screen, while the main game loads. The game closes its sound there and opens it again, and a sound callback that was still running could use memory the game had already freed. Closing now waits for it. Found from a player's crash report (issue #28); forcing the same timing crashed the old version and not this one.
- Moving the game files while the Launcher prepared shaders could leave the new place without them. Change… now waits until the preparing is done.
- In the Launcher's Settings, Change… for the game files could not be reached with a controller on the Profile tab.

## [1.0.5] - 2027-01-01

### Added

- The game fills 16:10 screens such as 1920x1200: you see more of the court above and below, with nothing stretched, instead of a black bar above and below. Movies stay 16:9. Screens between 16:9 and 16:10 are filled too; taller ones keep smaller bars. The new Graphics setting **Aspect ratio** is Auto by default; 16:9 brings back the original picture. Native only.

### Changed

- Slightly less work for the graphics card with MSAA on. The game reads the finished picture twice in a row, and its edges were smoothed again the second time. On an RX 7900 XT at 2x Resolution scale with 4x MSAA this saves about 0.04 ms a frame, 2 to 3 %. Not tested on integrated graphics.

## [1.0.4] - 2026-12-30

### Fixed

- A likely fix for the crash on Intel Arc graphics at the title screen, which could also end in a blue screen. A draw whose texture was still loading read a GPU descriptor the game had never filled in. On an AMD card, Vulkan's GPU validation reports this at the same point of the title screen, and no longer does. Not tested on an Intel GPU.
- Two more mistakes in how the renderer builds its pipelines, which some drivers may not tolerate: one vertex input was described twice, and with antialiasing on, some pipelines were put together from parts with different sample counts.
- A likely fix for a player's clothes and face turning black for a single frame, mostly just before a serve. When the game brought in a new texture, the player was drawn without it until it had loaded. The game now waits for new textures, up to 8 ms per frame. In a scripted match, frames drawn with a texture missing went from 74 to 4, all four in loading and intro scenes, at the same frame times. Not tested on a Steam Deck or on Windows.
- The log now says when a frame was drawn with textures still missing.

## [1.0.3] - 2026-12-29

### Added

- The build scripts also run on Linux, where they build the same Windows version (README, "Building the Windows version on Linux"). There is no native Linux version.

### Fixed

- The game could suddenly drop to one frame every few seconds, with the CPU and GPU almost idle, and stay that way until it was closed. It could also hang on a loading screen. The game's file reader sometimes missed that a read had finished and then waited forever, so nothing more could be loaded. It is rare: it showed up once, after 28 minutes of play. A test build that forces the race hung while loading without the fix and played a match with it.
- The game kept one CPU core fully busy while it waited for the graphics, in the menus and in matches. It now sleeps while it waits. In a match on a Ryzen 7 9800X3D through Proton, the game's main thread went from 100% to 27% of a core at the same 60 fps. This leaves more power for the GPU on handhelds; whether it cures the Steam Deck's slowdown in long sessions is not tested.

## [1.0.2] - 2026-12-28

### Added

- The project is now licensed under the GPL-3.0. Builds and changes may be shared only with their full source under the same license. The game's code and data are not covered and may not be shared.
- The session log gets a `session health` line every 30 seconds: frame rate, CPU time, page protection, cache sizes, memory and handles, so a session that slows down over time shows what grew.

### Fixed

- Clay courts had no dust, ball marks, footprints or slide marks. They show again when the ball bounces and when players run and slide.
- Created players had an empty portrait in Career and on the player select screens. Players saved before this fix keep the empty one; whether saving them again in the player creator restores it is not tested.
- Building from source failed when Visual Studio's newest compiler toolset needs a newer Clang than the pinned one: the build scripts now use the newest toolset that works with it.
- The first build of the shader converter left out `fmt.dll`, so the Launcher in a fresh source build could not prepare shaders.

### Security

- The Launcher is built with .NET 10.0.16 (SDK 10.0.405), which has Microsoft's security fixes since 10.0.12. Source checkouts need `scripts/bootstrap.ps1` once more.

## [1.0.1] - 2026-11-07

### Fixed

- On a PC with two GPUs, such as a gaming laptop, the game picks the discrete card instead of the first one Windows lists, which was often the integrated one. The shaders' pipeline cache is rebuilt once on those PCs.
- A freeze on the loading screen after the title screen, which happened on some launches: the GPU thread could run commands from memory the game hadn't written yet when the game moved its GPU command ring.
- Building from source stopped at configure on any commit after the `v1.0.0` tag, and a build on that tag rewrote `sdk_version` in `topspin4_manifest.toml`: the SDK took its version from the game's git tags instead of its own.
- The game no longer needs the Microsoft Visual C++ runtime installed: it ships beside the game and the shader converter. Without it, the shader step failed and the game could not start.

### Changed

- Players always get the Native renderer. Safe start and the Original preset use it too, the Renderer setting is gone from both Settings pages, and a saved Classic becomes Native. Classic crashed on Intel's Vulkan drivers within seconds of starting.
- When Native can't start, the game says why and ends instead of switching to Classic: the graphics card lacks a Vulkan feature it needs, Vulkan could not be set up, or the shaders are missing.
- Help says to attach the crash report before using Safe start, and that the newest log may be Safe start's own.

## [1.0.0] - 2026-11-01

### Added

- The Launcher's Achievements page shows which achievements you have earned: earned ones come first with their unlock date and an accent edge, locked ones are greyed with a padlock and show how to earn them. The header gives earned and total achievements and gamerscore, with a progress bar.
- An "Achievement unlocked" notice in the manner of the Xbox 360 dashboard's (a capsule with a green trophy badge at the bottom of the screen) replaces the small corner notice.
- Scene scripts can show any achievement's notice without unlocking it: `set achievement_toast <id>`.
- The game's main menu has two new rows: **PC SETTINGS** opens the Settings page, and **EXIT TO DESKTOP** quits the game as closing its window does.
- A **60 fps cutscenes** setting (Graphics, off by default) runs the match intro, close-ups between points, replays and changeovers at 60 fps instead of 30, at their original speed.
- A **Default** Graphics preset, beside Original and Enhanced: the settings a fresh install starts on.
- A **Gamertag** setting on the Launcher's new Profile tab: the name the game shows for your profile instead of "User". Saves stay in the same folder whatever the name.

### Changed

- The player help moved from README.md to HELP.md, which the release ships and the Launcher's Help opens. README.md is now the project page.
- A fresh install now starts on the Native renderer with Resolution scale Auto, 16x anisotropic filtering and Fix original glitches on (the Default preset). MSAA stays at the game's own. A setting you never changed in an existing install moves to the new default too.
- The Original preset is the Xbox 360 game's own look, whatever the defaults are.
- Safe start runs the Classic renderer with every setting at the original game's behaviour, instead of the defaults.
- The in-game Settings page looks like the game's own settings pages: grey and white row cells, an orange selected row, a grey help bar and the button prompts at the bottom.
- The Windows cursor is hidden over the game; it shows while the mouse moves and hides again when it rests.

- The art folder's achievement list keeps each achievement's ID and its "how to earn it" text. An art folder written by an earlier Launcher is read again from the prepared disc on the next start.

### Fixed

- The Launcher's **Help** opens in Notepad when Windows has no app for `.md` files, instead of failing.
- Setup's pipeline step runs once more when the game crashes during it. On AMD the driver could crash now and then while building pipelines; the same step then finished.
