# Updates and RecompLauncher support

Research date: 2027-01-02. Question: how do well-liked recomps handle updates, and what does
RecompLauncher need from this project? This note recommends; no code was changed and nothing was run.

**[inferred]** marks my own reasoning. Everything else was read in the source named beside it.

## Findings

1. **Updating by hand looks like a new install.** `scripts/package.ps1` puts everything in
   `TopSpin4Recomp-<version>/`, and ADR-0009 keeps the game files and saves in the folder of the exe.
   A new zip unpacked beside the old one has neither, so setup asks for the disc image again.
   HELP.md and the README don't say how to update. Issues #8 and #25 both ask.
2. **RecompLauncher already lists the game**, and its page is claimed by the owner's account. It
   has 0 of 4 launcher features. WWE All Stars has 4 of 4.
3. **Reports there are good:** 46 of 49 "Plays Great", 2 "Has Problems", 1 "Won't Run". All but
   three of the reports read were for 1.0.0 or 1.0.1. No report is from a Steam Deck.
4. **Full support is uncommon on Xbox 360:** 35 of the 440 Xbox 360 entries in
   `recomplauncher.com/pc-catalog.json` have all four features from their developer.

## How others update

| Project | What the player gets | Source |
| --- | --- | --- |
| Ship of Harkinian | Manual: extract over the old folder | shipofharkinian.com/setup-guide/update |
| Zelda 64: Recompiled | Manual: overwrite; saves are stored elsewhere | v1.2.2 release notes |
| Unleashed Recompiled | Asks at the title screen, then opens the release page and quits | `install/update_checker.cpp`, `patches/CTitleStateIntro_patches.cpp` |
| WWE All Stars (ours) | The Launcher links to the new release; no download | `Launcher.Core/UpdateCheck.cs` |
| Hookshot | An Update button in the launcher; saves and settings are kept | its README, "Updating" |
| Lost Odyssey Recomp | Downloads, checks, replaces the files, and rolls back on a failure | `LostOdysseyRecomp/updater/update.h` |
| WWE SvR 2011 PC | Installs from its launcher; resumes downloads and works around GitHub's hourly limit | `port/launcher/updater.c` |

The most popular ports only link or explain. The best experience is the last three: one button,
nothing lost.

## What RecompLauncher needs

From its `docs/DEVELOPERS.md` and `docs/ADD-SUPPORT.md` at `0ea6b70`. The file is
`recomplauncher.json`, at the top of the release zip.

| Feature | Needs | Here today |
| --- | --- | --- |
| Easy Setup | `inputs` (disc by title ID `54540859`, Title Update 1), a windowless `prepare` with `progress` lines, `start` | `topspin4-setup` does the work, but isn't in the zip and prints other lines |
| Straight to Game | `"opens": "game"`, so Play skips our window | No such option in the Launcher |
| Game Settings | `config` and `settings` for a TOML file | `userdata/topspin4.settings.toml`, and the game exports its settings list |
| Cloud Saves | `saves` | Saves are in `userdata` |

Also:

- No self-update and no update check when `RECOMPLAUNCHER=1`. Our updater must turn itself off there.
- `prepare` runs again after each release. It must finish fast, without the disc, when nothing changed.
- A wrong file is reported as `wrong-input <id> <reason>`, so the player can pick again.
- Exit codes above 255 lose their upper part through Proton. `GPUF` and `NATV` are above it, so the
  Launcher has to translate them to small ones.
- They ask for releases built by CI, but don't require it. This repository has no CI.
- Linux runs the Windows zip through Proton. A Linux download that only wraps Proton isn't allowed.
- Xbox 360 achievements may work with a recent ReXGlue, or through their C library, as in All Stars
  (`b3195d9`). This is extra and not one of the four features.

**Folder choice.** Their guide prefers one data folder, `{install}/recompdata`, but also allows
writing in `{install}`. Keep `{install}`: the catalog already has `{game}\userdata` for this game,
and moving would hide the saves and game files of people who play through RecompLauncher now. With
`prepare.done` on `{install}/gamedata/.topspin4-prepared` and the `updatedata` one, they should
count as set up. **[inferred]** Needs a test in RecompLauncher.

## Recommendation

In this order. Each part is useful alone.

1. **Explain updating** in HELP.md, the README and the release notes: close the game, copy the new
   files over the old folder; no disc image needed.
2. **Bring over an older version.** On first run, the setup page offers "I already have Top Spin 4
   Recomp", finds `TopSpin4Recomp-*` folders beside it, and takes over the game files, saves and
   settings. This helps everyone on a version without an updater.
3. **RecompLauncher full support**, following All Stars: `--setup` and `--play` in the Launcher, and a
   `recomplauncher.json` generated from the settings export and checked by a test.
4. **One-click update in the Launcher.** Check GitHub at start, show "Update to x.y.z" with the
   changes, and install only when pressed. Play is never blocked. Download to a folder inside the
   install, compare with the SHA-256 GitHub gives for the file, rename the old program files
   aside, move the new ones in, restart, and put the old ones back if a step fails. Never touch
   `gamedata`, `updatedata`, `userdata`, `cache` or `logs`. A setting turns the check off.
5. **Later:** achievements in RecompLauncher, and CI for the parts that need no game data.

Installing silently isn't recommended: a bad release would reach everyone before anyone could
report it. **[inferred]**

## Not checked

- RecompLauncher itself was not installed, and no `recomplauncher.json` was tried.
- HTTPS downloads and replacing a running exe under Proton.
- The other projects' updaters were read, not used.
