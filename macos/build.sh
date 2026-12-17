#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."

app="build/Emoticon Paste.app"
bin="$app/Contents/MacOS/EmoticonPaste"
resources="$app/Contents/Resources"
mkdir -p "$resources" "$app/Contents/MacOS" build/AppIcon.iconset
cp macos/Info.plist "$app/Contents/"
cp src/Faces.tsv "$resources/"
plutil -lint "$app/Contents/Info.plist"
xcrun swift macos/Icon.swift build/AppIcon.iconset
iconutil -c icns build/AppIcon.iconset -o "$resources/AppIcon.icns"

for cpu in arm64 x86_64; do
    xcrun swiftc -swift-version 5 -O -target "$cpu-apple-macosx13.0" \
        -module-name EmoticonPaste -sdk "$(xcrun --show-sdk-path)" \
        macos/Library.swift macos/PickerView.swift macos/App.swift -o "build/EmoticonPaste-$cpu"
done
lipo -create build/EmoticonPaste-{arm64,x86_64} -output "$bin"
lipo "$bin" -verify_arch arm64 x86_64
codesign --force --sign - --timestamp=none "$app"
codesign --verify --strict --verbose "$app"
ditto -c -k --keepParent --norsrc "$app" build/EmoticonPaste-macOS.zip
shasum -a 256 build/EmoticonPaste-macOS.zip
