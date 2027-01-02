# Top Spin 4 Recomp: help

What the Launcher's Help button opens: setting up, playing, and what to do when something goes wrong.

## What you need

Two files, both from your own copy of the game:

1. **A disc image (`.iso`)** of your own Top Spin 4 Xbox 360 disc. Only one edition works: the disc with media ID `60819732`. The Launcher tells you if the file you picked is another edition or another game.
2. **Title Update 1**, the update file Top Spin 4 received on Xbox 360. The port is built on it and does not run without it.

The Launcher never changes your disc image or update file. It copies the game files it needs (about 6 GB) into the game folder (beside `topspin4.exe`) once. Everything the game and the Launcher write, including your settings and saves, stays in that folder, so copying it copies the whole install and deleting it removes everything. The folder must be one you can write to (not Program Files).

## Dumping your own disc

Make an image of your own Top Spin 4 disc on an Xbox 360 or a PC with a compatible disc drive, using a disc-dumping tool of your choice, and save it as an `.iso` file. Pick that file in the Launcher's setup.

## Getting Title Update 1 from your own console

Title Update 1 is a content package your console stored when it downloaded the update. Copy it from your console's storage (from the `Content` or `Cache` folder on its hard drive or USB drive) to your PC. The file is named like `TU_1A5822P_000000C000000.0000000000083`, with no extension. Pick it in the Launcher's setup.

## Updating to a new version

**From 1.1.0 on**, the Launcher looks for a new version when it starts and shows it above **Play**, with what changed. Open it and choose **Update now**: it downloads the new version, checks it, swaps the program files and starts again. Your game files, saves and settings stay where they are. Nothing is downloaded or installed until you choose it. To stop it looking, turn off the check under **Settings**, **Updates**; you can still check by hand there.

**From 1.0.5 or older**, the Launcher has no updater yet, so this one time:

1. Download the new zip and extract it to a new folder, next to the old one.
2. Start `topspin4-launcher.exe` in the new folder. It finds the old folder by itself, or you can pick it with **Choose its folder...**.
3. Choose **Use this game**. Your game, saves and settings come along, and you don't need the disc image again.

Play from the new folder from then on, and delete the old one once the new one works (not if you extracted the new one inside it: that would delete both). A Top Spin 4 shortcut you made follows along. On Windows the game files usually move over at once; on another drive, and on Linux or a Steam Deck, about 6 GB is copied first, which takes a few minutes.

You can also extract the new zip and copy its files over the old folder, replacing them. That keeps everything too.

The first start after an update can take a few minutes while the game's shaders are prepared again.

## RecompLauncher

[RecompLauncher](https://recomplauncher.com) can set the game up, start it, change its settings and back up your saves. It also installs new versions, so the Launcher's own updater is off for a game it keeps. Your gamertag is the one setting it can't show: change it in this Launcher, which is `topspin4-launcher.exe` in the game's folder.

If you already played before RecompLauncher could set the game up, it asks once for your disc image and Title Update 1. Nothing is copied again, and your saves and settings stay. If you no longer have the files, choose **Skip Easy Setup**: Play then opens this Launcher, and the game works as before.

## Changing settings

Every setting is in the Launcher's **Settings**, one tab per section, so you can set the game up before you play. You can also change them in the game, while playing, on its own Settings page (all but the gamertag):

- In the game's main menu, choose **PC SETTINGS**.
- On a keyboard, press **F4**.
- On a controller, hold **Back** and **Start** together.

To quit, choose **EXIT TO DESKTOP** in the main menu, or close the window.

A fresh install starts on the **Default** Graphics preset: Resolution scale Auto, 16x anisotropic filtering, and the original game's loading-screen flash fixed. **Original** sets the image settings back to the Xbox 360 game's own look, and **Enhanced** adds 4x MSAA. **Aspect ratio** Auto (the default) fills a 16:10 screen, such as 1920x1200, with more of the court above and below; movies keep their black bars. **16:9** is the original picture with bars on such a screen. The presets don't change it. **60 fps cutscenes** (off by default) plays the match intro, replays and changeovers at 60 fps instead of 30, at their original speed.

In either Settings page, press A (or Enter) on a row to change it. To remap a key or button, press A on its row, then the key or button to use; Esc or B cancels. Changes are saved at once to the Settings file in the game folder (`userdata`), so the Launcher and the game show the same values.

Your **gamertag**, the name the game shows for your profile, is on the Launcher's **Profile** tab: type it and press Enter. It can have up to 15 letters, digits and spaces, starts with a letter, and shows from the next start. Your saves stay where they are.

The game's **language** is on the same tab, in the Launcher and in the game: English, German, French, Spanish or Italian. It changes from the next start. The Launcher itself is in English, so its Achievements page shows the English names.

## Achievements

The Launcher's **Achievements** page lists every achievement on your disc. The ones you have earned come first, newest first, with the date you earned them; locked ones are greyed out with a padlock and say how to earn them. When you earn one in the game, an "Achievement unlocked" notice slides in at the bottom of the screen. Your unlocks are saved in the game folder (`userdata\achievements`).

## If the game will not start

Open the Launcher and use **Safe start** under "Trouble starting?". It runs one session with every setting at the original game's behaviour and the game in English, and leaves your Settings file unchanged.

If the game says it can't run on your graphics card, Safe start won't help: that card lacks a Vulkan feature the game needs. Update the graphics driver. On a PC with two graphics cards, the game uses the discrete one.

After a crash or a graphics failure the Launcher comes back with Safe start up front, and after a crash with **Open crash report** to attach to your issue. Attach the report before you use Safe start: the button goes away once a session closes normally. The report stays in the `logs` folder as `crash-*.zip`.

## Starting without the Launcher

**Create shortcut** on the Launcher's home screen puts "Top Spin 4" on your Desktop and in the Start menu. It starts the game directly with your saved settings, and creating it again replaces the old one. If setup is missing or the game files were moved away, the game opens the Launcher on the setup page and says why.

## Logs

The Launcher's **Open logs** button opens the `logs` folder beside the game. When you report a problem, attach the newest log from the session it happened in, and for a crash the newest `crash-*.zip`. If you used Safe start since then, the newest log is from Safe start, not from the problem.
