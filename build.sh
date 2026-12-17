#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

if ! xcrun --find swiftc >/dev/null 2>&1; then
    printf '%s\n' 'Swift compiler not found. Install Xcode Command Line Tools with: xcode-select --install' >&2
    exit 1
fi

app="$PWD/build/Christmas Snow.app"
mkdir -p "$app/Contents/MacOS"
plutil -lint Info.plist
cp Info.plist "$app/Contents/Info.plist"
xcrun swiftc ChristmasSnow.swift \
    -O \
    -target "$(uname -m)-apple-macosx12.0" \
    -framework AppKit \
    -framework CoreGraphics \
    -o "$app/Contents/MacOS/ChristmasSnow.new"
mv "$app/Contents/MacOS/ChristmasSnow.new" "$app/Contents/MacOS/ChristmasSnow"
codesign --force --sign - "$app"
printf 'Built: %s\nRun: open "%s"\n' "$app" "$app"
