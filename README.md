# ❄️ Christmas Snow for macOS

<p align="center">
  A festive, see-through holiday overlay for your Mac.
</p>

<p align="center">
  <a href="https://github.com/aruldharshan/macchristmasdecor/releases/latest/download/Christmas-Snow-macOS-universal.zip"><strong>⬇️ Download the latest app</strong></a>
  &nbsp;·&nbsp;
  <a href="https://github.com/aruldharshan/macchristmasdecor/releases/latest">Release notes</a>
</p>

<p align="center">
  macOS 12+ &nbsp;·&nbsp; Apple Silicon and Intel &nbsp;·&nbsp; Built with Swift and AppKit
</p>

Snow falls over your desktop and open apps, with glowing lights, decorated
trees, and an occasional Santa-and-reindeer flyby. The overlay is click-through,
so you can keep using your Mac normally.

## What’s included

- Falling snow, with a little animated character that clears accumulated snow.
- Five trees on each display, arranged unevenly and decorated with glowing lights.
- Animated U-shaped hanging lights.
- Occasional Santa and reindeer flybys.
- Snow trim on visible app-window tops, including extended displays.
- A menu-bar snowflake to pause, resume, or quit.

## Download and install

1. **[Download Christmas Snow](https://github.com/aruldharshan/macchristmasdecor/releases/latest/download/Christmas-Snow-macOS-universal.zip)**.
2. Unzip the download.
3. Move **Christmas Snow.app** into **Applications**, then open it.
4. Find the snowflake in the menu bar to pause or quit the overlay.

### Windows 10 and 11

The Windows app is a separate native build, with falling snow, decorated trees,
hanging lights, Santa flybys, and a notification-area menu to pause or quit.
When a Windows-enabled release is published, download
[`Christmas-Snow-Windows-x64.zip`](https://github.com/aruldharshan/macchristmasdecor/releases/latest/download/Christmas-Snow-Windows-x64.zip),
extract it, and run **ChristmasSnow.exe**. Use its snowflake notification-area
icon to pause, resume, or quit. The self-contained build does not require a
separate .NET installation.

> **First launch:** This release is ad-hoc signed, not Developer ID signed or
> notarized. macOS may block it or show a security warning. If you trust this
> download, use the supported **Open Anyway** option in **System Settings →
> Privacy & Security**. Do not disable Gatekeeper globally.

## Build from source

The included build script creates a universal app for Apple Silicon and Intel.
You’ll need macOS 12 or later, Git, and Xcode Command Line Tools (or Xcode).

```sh
xcode-select --install # Skip if the tools are already installed
git clone https://github.com/aruldharshan/macchristmasdecor.git
cd macchristmasdecor
bash build.sh
open "build/Christmas Snow.app"
```

To build the Windows version, use Windows 10/11 with the .NET 10 SDK:

```powershell
dotnet publish Windows/ChristmasSnow.Windows/ChristmasSnow.Windows.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o publish
```

The app has no regular window or Dock icon. Its decorations appear after launch;
use the menu-bar snowflake to control it. Santa’s first flyby starts about five
seconds after launch and repeats every 75 seconds while animation is running.

## Displays and behavior

Each connected display gets its own snow, trees, and lights. The overlay updates
when the display arrangement changes. Snow at the bottom sits above the Dock’s
reserved area when macOS reports one.

Full-screen apps, Spaces, Mission Control, auto-hidden Dock settings, and
system-level windows can affect what the overlay covers. It is not intended to
cover security prompts. The app does not automatically start at login.

## Privacy

The app has no networking, analytics, or account sign-in. It draws its graphics
locally. To place snow trim along visible app windows, it reads window metadata
such as positions and sizes through Core Graphics; it does not capture
screenshots or read window contents. No Accessibility permission is requested.
macOS privacy restrictions may limit access to window metadata.

## Customize

Edit [ChristmasSnow.swift](./ChristmasSnow.swift), quit the running app from the
menu-bar snowflake, then rebuild with `bash build.sh`. If you installed a copy
in Applications, replace it with the newly built app.

| Decoration | Code to explore |
| --- | --- |
| Snow amount and speed | `SnowView.init` and the `Flake` values |
| Tree positions | `treePositions` |
| Tree size and lights | `draw(_:)` and `drawTree(x:scale:)` |
| Hanging lights | `drawLights()` |
| Santa timing and appearance | `drawSantaFlyby()` and `drawSantaTeam(phase:)` |
| Snow accumulation | The depth limit in `tick(_:)` |

## Troubleshooting

- **No decorations:** Check that the app is running and not paused. Look for
  the snowflake in the menu bar or its overflow area.
- **Display changes:** Quit and reopen the app if overlays do not match the
  current monitor arrangement.
- **Compiler missing:** Install Command Line Tools and check with
  `xcrun swiftc --version`.
- **Higher CPU or battery use:** The overlay animates continuously at about
  30 updates per second. Pause or quit it when you do not need it.

## Project files

```text
ChristmasSnow.swift   Overlay, animations, and menu-bar controls
Info.plist            App bundle metadata
build.sh              Universal app build script
Windows/              Windows 10/11 desktop app and release build
```
