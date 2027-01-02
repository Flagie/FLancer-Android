# FLancer

An Android port of [Librelancer](https://github.com/Librelancer/Librelancer), an open-source reimplementation of *Freelancer* (2003). Port by Flagie.

> **Status: playable, still being tested.** Most known bugs have been fixed, but the port needs more testing.

## Requirements

- Android 7.0 or newer, arm64, with OpenGL ES 3
- Your own copy of the original Freelancer game data (not included in this repository or the APK)

Tested on a vivo I2219 (Android 14, Adreno 710).

### Which game data to use

- **Low-end phones:** use vanilla *Freelancer*.
- **Faster phones:** [Freelancer: HD Edition](https://github.com/FLHDE/freelancer-hd-edition) is also supported. Its large textures need more storage and memory.

## Installation

1. Download the latest APK from [Releases](https://github.com/Flagie/FLancer-Android/releases/latest).
2. Install it and open **FLancer**.
3. Add your game data in one of two ways. Both need the full game folder, including `EXE/freelancer.ini`.
   - **Use game folder:** the game reads the files directly from the folder, without a ZIP or a second copy. Allow file access when Android asks.
   - **Import data (ZIP):** the files are copied into the app.
4. Tap **Play**.

The launcher is available in Indonesian (default) and English.

## Controls

- **Touch buttons:** throttle, fire, missile, target, boost, cruise, pause and skip, with an editable layout.
- **Swipe steering:** drag on the screen to use it as an invisible joystick.
- **Gyroscope:** optional motion steering.
- **Waypoints:** tap a waypoint to show **GO TO**. Tap it again for **CANCEL**.
- **Contact list:** drag to move the highlight, then tap to select.
- **Weapons:** the gun icon in the top bar opens and closes the weapon list.
- Press the Android back button to open the exit menu, which also has **Save log**.

## Gameplay assists

These are on by default:

- **Auto aim:** locks onto one hostile ship while you steer.
- **Auto fire:** fires when the target is in range.
- **Auto route:** flies to a new waypoint and docks at planets, stations and jump gates.

## Known issues

- Skipping cutscenes may not work and can make sounds repeat.
- Blue blocks may appear in the top-left corner.
- Some launcher graphics settings are not connected to the engine yet.
- The device can get warm during long sessions.

## Building

APKs are built automatically with GitHub Actions and published on the [Releases](https://github.com/Flagie/FLancer-Android/releases) page. Signing requires the `KEYSTORE_BASE64` and `KEYSTORE_PASSWORD` repository secrets.

## Reporting problems

Save a log (**Save log** in the exit menu, or **Settings > Debug**) and attach it to an [issue](https://github.com/Flagie/FLancer-Android/issues) in this repository. Please do not report Android port problems to the upstream Librelancer project.

## Credits and license

The game engine is [Librelancer](https://librelancer.net) by Callum McGing and contributors, released under the [MIT License](LICENSE). This project is not affiliated with Librelancer, Microsoft or Digital Anvil.
