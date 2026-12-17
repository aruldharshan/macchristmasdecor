# ❄️ Christmas Snow for macOS

<p align="center">A festive, see-through holiday overlay for your Mac.</p>

<p align="center">
  <a href="https://github.com/aruldharshan/macchristmasdecor/releases/latest/download/Christmas-Snow-macOS-universal.zip"><strong>⬇️ Download the latest app</strong></a>
  &nbsp;·&nbsp;
  <a href="https://github.com/aruldharshan/macchristmasdecor/releases/latest">Release notes</a>
</p>

<p align="center">macOS 12+ · Apple Silicon and Intel · Swift + AppKit</p>

Snow falls over your desktop and open apps, with glowing lights, decorated trees, and an occasional Santa-and-reindeer flyby. The overlay is click-through, so you can keep using your Mac normally.

## What’s included

- Falling snow and an animated character that clears accumulated snow.
- Five unevenly placed trees on each display, with glowing lights.
- Animated U-shaped hanging lights.
- Occasional Santa and reindeer flybys.
- Snow trim on visible app-window tops, including extended displays.
- A menu-bar snowflake to pause, resume, or quit.

## Download and install

1. **[Download Christmas Snow](https://github.com/aruldharshan/macchristmasdecor/releases/latest/download/Christmas-Snow-macOS-universal.zip)**.
2. Unzip the download.
3. Move **Christmas Snow.app** into **Applications**, then open it.
4. Use the snowflake in the menu bar to pause or quit.

> **First launch:** This release is ad-hoc signed, not Developer ID signed or notarized. macOS may show a security warning. If you trust the download, use **Open Anyway** in **System Settings → Privacy & Security**. Do not disable Gatekeeper globally.

## Build from source

The ready-to-run release is universal for Apple Silicon and Intel. To build it yourself, you’ll need macOS 12 or later, Git, and Xcode Command Line Tools (or Xcode).

<pre><code>xcode-select --install
 git clone https://github.com/aruldharshan/macchristmasdecor.git
 cd macchristmasdecor
 bash build.sh
 open "build/Christmas Snow.app"</code></pre>

The app has no regular window or Dock icon. Its decorations appear after launch; use the menu-bar snowflake to control it. Santa’s first flyby starts about five seconds after launch and repeats every 75 seconds while animation is running.

## Displays, privacy, and performance

Each connected display gets its own snow, trees, and lights. Full-screen apps, Spaces, Mission Control, and system-level windows can affect what the overlay covers; it is not intended to cover security prompts. The app does not automatically start at login.

The app has no networking, analytics, or account sign-in. It draws its graphics locally. For snow trim, it reads visible window metadata such as positions and sizes; it does not capture screenshots or read window contents. macOS privacy restrictions may limit access to that metadata.

The overlay animates continuously at about 30 updates per second. Pause or quit it when you do not need it to reduce CPU or battery use.

## Customize

Edit ChristmasSnow.swift, quit the running app from the menu-bar snowflake, then rebuild with bash build.sh. If you installed a copy in Applications, replace it with the newly built app.

## Troubleshooting

- **No decorations:** Check that the app is running and not paused; look for the snowflake in the menu-bar overflow area.
- **Display changes:** Quit and reopen the app if overlays do not match the current monitor arrangement.
- **Compiler missing:** Install Command Line Tools and check with xcrun swiftc --version.

## Project files

- ChristmasSnow.swift — overlay, animations, and menu-bar controls
- Info.plist — app bundle metadata
- build.sh — build script
