# Mac Christmas Decor

A native, click-through Christmas overlay for your Mac. Snow falls over your
desktop and apps, lights hang across your displays, and Santa occasionally
flies past with his reindeer.

Built with Swift, AppKit, and Core Graphics. No browser extension, server,
third-party packages, or image downloads are needed.

## Features

- Falling snow that keeps running when browser windows are minimized.
- Accumulating snow and a little animated snow-clearing character.
- Five trees per screen, with uneven randomized positions, glowing stars,
  and softly pulsing red-and-gold lights.
- Hanging U-shaped lights with a flowing glow pattern.
- A burgundy-and-antique-gold Santa sleigh flyby with animated reindeer.
- Snow trim on visible app-window tops, including on extended displays.
- Click-through overlay windows that do not steal keyboard focus.
- A snowflake menu-bar item to pause, resume, or quit.

## Requirements

- macOS. The build targets macOS 12 or later; runtime testing has been on macOS 26.
- Xcode Command Line Tools or Xcode, including the Swift compiler.
- Git to clone the repository.

The script builds for the Mac you run it on: Apple Silicon or Intel. It does
not produce a universal binary.

## Build and run

### 1. Install Apple's developer tools

If you do not already have Xcode or Command Line Tools:

```sh
xcode-select --install
```

Finish the installer before continuing. You can check the compiler with:

```sh
xcrun swiftc --version
```

### 2. Get the code

```sh
git clone https://github.com/aruldharshan/macchristmasdecor.git
cd macchristmasdecor
```

### 3. Build the app

```sh
bash build.sh
```

This creates `build/Christmas Snow.app`. Generated app bundles and binaries are
not committed to the repository.

### 4. Start decorating

```sh
open "build/Christmas Snow.app"
```

There is no normal app window or Dock icon. Look for the **snowflake in the
menu bar**. Snow and decorations appear over your desktop and open apps.
Santa's first flyby begins approximately five seconds after launch and repeats
every 75 seconds while the animation is running.

To keep the app outside the repository, open the build folder:

```sh
open build
```

Drag **Christmas Snow.app** into **Applications**, then launch it from there.
The app runs independently of Terminal or your code editor.

## Controls

Click the **snowflake menu-bar icon**:

| Action | Result |
| --- | --- |
| Pause Snow | Hides the decorations and pauses animation. |
| Resume Snow | Shows the decorations and resumes animation. |
| Quit Christmas Snow | Stops the app and removes all decorations. |

You can keep clicking, typing, and using your apps normally underneath the
decorations. Closing or minimizing a browser does not quit the overlay.
The app does not automatically start at login.

## Extended displays

The app creates a separate overlay for each connected screen and rebuilds
overlays when the display configuration changes. Trees and hanging lights
appear on each display. Santa follows a shared desktop-wide flight path.

Snow at the bottom is offset above the Dock's reserved area. With an
auto-hidden Dock, macOS may not reserve that space. Full-screen apps, Spaces,
Mission Control, and system-level windows can affect overlay visibility;
decorations are not intended to cover system security prompts.

## Customize the decorations

Edit [ChristmasSnow.swift](./ChristmasSnow.swift), quit the running app using
the snowflake menu, and rebuild with `bash build.sh`. Then reopen the app.
If you installed it in Applications, replace that copy with the new build.

Useful places to start:

| Setting | Where to edit |
| --- | --- |
| Snowflake count and speed | `SnowView.init` and the `Flake` values. |
| Tree positions | `treePositions`: five normalized horizontal ranges, randomized once per overlay. |
| Tree sizes and lights | The tree loop in `draw(_:)` and `drawTree(x:scale:)`. |
| Hanging-light colors and U-shaped depth | `drawLights()`. |
| Santa's size and flyby interval | The scale and timing in `drawSantaFlyby()`. |
| Santa, sleigh, and reindeer styling | `drawSantaTeam(phase:)`. |
| Maximum snow accumulation | The depth limit in `tick(_:)`. |

## Privacy and permissions

The application has no networking, analytics, or account sign-in. It draws its
own graphics locally. To place snow trim, it reads on-screen window metadata
(including positions and sizes) through Core Graphics; it does not capture
screenshots or read window contents.

No Accessibility permission is requested. Availability of window metadata
depends on macOS privacy restrictions. If window-top trim is unavailable,
the independent falling snow, trees, and lights can still run.

## Troubleshooting

**No decorations appear**

- Confirm the app is running and select **Resume Snow** if paused.
- Check the menu bar, including its overflow area if you use a menu-bar manager.
- Quit and reopen the app after changing display arrangements.
- If it has exited, check Console or `~/Library/Logs/DiagnosticReports` for a
  `ChristmasSnow` crash report when reporting the issue.

**The compiler cannot be found**

Install Command Line Tools, finish its installer, and retry `xcrun swiftc --version`.
If multiple Xcode installations are present, check `xcode-select -p` points to
the developer tools you intend to use.

**macOS warns about opening the app**

The script uses local ad-hoc signing, not Apple Developer ID signing or
notarization. Build from source on your own Mac. For a trusted downloaded copy,
use macOS's supported **Open Anyway** flow in Privacy & Security if available.
Do not disable Gatekeeper globally.

**Fans or battery usage increase**

This is a continuously animated overlay, running at roughly 30 updates per
second. Pause or quit it when not needed, or reduce snowflake count in the source.

## Project layout

```text
ChristmasSnow.swift   Native overlay, animation, and menu-bar controls
Info.plist            App bundle metadata
build.sh              Build and locally sign the app
build/                Generated app (ignored by Git)
```
