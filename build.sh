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

binary="$app/Contents/MacOS/ChristmasSnow"
arm64_binary="$binary.arm64"
x86_64_binary="$binary.x86_64"
universal_binary="$binary.universal"
cleanup() {
    rm -f "$arm64_binary" "$x86_64_binary" "$universal_binary"
}
trap cleanup EXIT

for arch in arm64 x86_64; do
    xcrun swiftc ChristmasSnow.swift \
        -O \
        -target "$arch-apple-macosx12.0" \
        -framework AppKit \
        -framework CoreGraphics \
        -o "$binary.$arch"
done

lipo -create "$arm64_binary" "$x86_64_binary" -output "$universal_binary"
mv "$universal_binary" "$binary"
cleanup
trap - EXIT

codesign --force --sign - "$app"
printf 'Built universal app: %s\nRun: open "%s"\n' "$app" "$app"
