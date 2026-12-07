#!/bin/bash
# Builds a universal dist/Colonel.app.
# Signs it with $SIGN_IDENTITY (e.g. "Developer ID Application: Name (TEAMID)"), or ad hoc when unset.
set -euo pipefail
cd "$(dirname "$0")/.."

VERSION=$(cat VERSION)
APP=dist/Colonel.app
ARCHS=(--arch arm64 --arch x86_64)

swift build -c release "${ARCHS[@]}"
BIN="$(swift build -c release "${ARCHS[@]}" --show-bin-path)/Colonel"

rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$BIN" "$APP/Contents/MacOS/Colonel"
cp Resources/emoji.json Resources/AppIcon.icns Resources/MenuBarIcon.pdf Resources/gemoji-LICENSE "$APP/Contents/Resources/"
sed "s/__VERSION__/$VERSION/g" Resources/Info.plist > "$APP/Contents/Info.plist"
xattr -cr "$APP" # codesign refuses Finder info and other extended attributes

if [ -n "${SIGN_IDENTITY:-}" ]; then
  codesign --force --options runtime --timestamp --sign "$SIGN_IDENTITY" "$APP"
else
  codesign --force --options runtime --sign - "$APP"
fi
codesign --verify --strict "$APP"
echo "Built $APP ($VERSION)"
