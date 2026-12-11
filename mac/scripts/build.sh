#!/bin/bash
# Builds a universal dist/Colonel.app.
# Signs it with $SIGN_IDENTITY (e.g. "Developer ID Application: Name (TEAMID)"), or ad hoc when unset.
set -euo pipefail
cd "$(dirname "$0")/.."

VERSION=$(cat ../VERSION)
DATA=../shared/data # the emoji and words, shared with the Windows app
APP=$(mktemp -d)/Colonel.app # signed outside the repo, where iCloud Drive can't add Finder info
ARCHS=(--arch arm64 --arch x86_64)

swift build -c release "${ARCHS[@]}"
BIN="$(swift build -c release "${ARCHS[@]}" --show-bin-path)/Colonel"

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$BIN" "$APP/Contents/MacOS/Colonel"
cp -R Resources/AppIcon.icns Resources/MenuBarIcon.pdf "$DATA/emoji.json" "$DATA/gemoji-LICENSE" "$DATA/emojilib-LICENSE" \
  "$DATA/unicode-LICENSE" "$DATA/languages" "$APP/Contents/Resources/"
sed "s/__VERSION__/$VERSION/g" Resources/Info.plist > "$APP/Contents/Info.plist"
xattr -cr "$APP" # codesign refuses Finder info and other extended attributes

if [ -n "${SIGN_IDENTITY:-}" ]; then
  codesign --force --options runtime --timestamp --sign "$SIGN_IDENTITY" "$APP"
else
  codesign --force --options runtime --sign - "$APP"
fi
codesign --verify --strict "$APP"

rm -rf dist/Colonel.app
mkdir -p dist
ditto --noextattr "$APP" dist/Colonel.app
rm -rf "$(dirname "$APP")"
echo "Built dist/Colonel.app ($VERSION)"
