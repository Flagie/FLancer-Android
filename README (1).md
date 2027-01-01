# FLauncer

An Android port of [Librelancer](https://github.com/Librelancer/Librelancer), an open-source reimplementation of *Freelancer* (2003). Port by Flagie.

> **Status: playable, work in progress.** The game loads and runs on Android. Touch controls and performance tuning are still to come, so expect bugs.

## Requirements

- Android 7.0 or newer, arm64, with OpenGL ES 3
- Your own copy of the original Freelancer game data (not included in this repository or the APK)

## Installation

1. Download the latest APK from [Releases](https://github.com/Flagie/FLancer-Android/releases/latest).
2. Install it and open **FLauncer**.
3. In the launcher, import your game data as a ZIP file. It must contain the full game folder, including `EXE/freelancer.ini`.
4. Tap **Play**.

To return to the launcher, press the Android back button and confirm. The exit dialog also has **Save log**.

## Launcher features

- Game data import from ZIP, with a progress bar
- English and Indonesian interface
- Screen resolution shown on the home screen and in **Settings > Display**
- In-game FPS meter (**Settings > Display > FPS**)
- Debug log, device and OpenGL ES information, and log export

Some graphics and control settings (aspect ratio, stretch, smoothing, FPS limit and the touch options) are not connected to the engine yet.

## Mods (experimental)

Enable these in **Settings > Mods**. They are single player only and have not been fully tested in game.

- **Auto aim:** guns lead the selected hostile ship while it is on screen.
- **Auto fire:** guns fire when that ship is in range. Missiles are not fired.
- **Auto route:** after choosing **Best Path** on the nav map, the ship flies to the next jump gate or trade lane and docks. If you cancel the autopilot, it will not restart for that route point.

## Roadmap

- [x] Automated APK builds with GitHub Actions
- [x] SDL3 and OpenGL ES rendering
- [x] Native arm64 libraries
- [x] Game data loading and gameplay
- [x] Launcher redesign, exit dialog and FPS meter
- [ ] Test auto aim, auto fire and auto route
- [ ] Subtitles
- [ ] Touch controls
- [ ] Gyroscope flight controls
- [ ] Performance improvements

## Reporting problems

In the launcher, open **Settings > Debug > Save log**, then attach the file to an [issue](https://github.com/Flagie/FLancer-Android/issues) in this repository. Please do not report Android port problems to the upstream Librelancer project.

## Credits and license

The game engine is [Librelancer](https://librelancer.net) by Callum McGing and contributors, released under the [MIT License](LICENSE). This project is not affiliated with Librelancer, Microsoft, or Digital Anvil.
