#!/bin/bash
# Makes dist/Colonel-<version>.dmg to attach to a GitHub release.
#
# For a download that opens without a Gatekeeper warning, set both:
#   SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)"
#   NOTARY_PROFILE=colonel   # saved once with: xcrun notarytool store-credentials colonel
# Without them the app is signed ad hoc, and people have to allow it in System Settings.
# Finder lays out the disk window, so the first run asks to let your terminal control Finder.
set -euo pipefail
cd "$(dirname "$0")/.."

VERSION=$(cat ../VERSION)
DMG=dist/Colonel-$VERSION.dmg

scripts/build.sh
rm -f "$DMG"

STAGE=$(mktemp -d)
ditto --noextattr --norsrc dist/Colonel.app "$STAGE/Colonel.app"
# iCloud Drive can tag the bundle with Finder info, which strict signing checks reject.
xattr -cr "$STAGE/Colonel.app"
codesign --verify --strict "$STAGE/Colonel.app"
ln -s /Applications "$STAGE/Applications"
mkdir "$STAGE/.background"
cp Resources/DmgBackground.tiff "$STAGE/.background/background.tiff"

# Finder saves the background and icon positions into the disk's .DS_Store.
# The positions match the art in assets/dmg-background.svg.
WORK=$(mktemp -d)
RW=$WORK/Colonel.dmg
MNT=$WORK/mnt # a private mount point, so a Colonel disk that's already open doesn't get in the way
hdiutil create -quiet -volname Colonel -srcfolder "$STAGE" -fs HFS+ -format UDRW -size 20m "$RW"
hdiutil attach -quiet -readwrite -noverify -noautoopen -mountpoint "$MNT" "$RW"
osascript - "$MNT" <<'EOF'
on run argv
  tell application "Finder"
    set d to folder (POSIX file (item 1 of argv) as alias)
    open d
    set w to container window of d
    set current view of w to icon view
    set toolbar visible of w to false
    set statusbar visible of w to false
    set bounds of w to {200, 120, 860, 548}
    set opts to icon view options of w
    set arrangement of opts to not arranged
    set icon size of opts to 128
    set text size of opts to 13
    set background picture of opts to file ".background:background.tiff" of d
    -- Out of sight for anyone who shows hidden files, and out of the way of the two icons.
    repeat with n in {".background", ".fseventsd"}
      if exists item n of d then set position of item n of d to {900, 600}
    end repeat
    set position of item "Colonel.app" of d to {170, 190}
    set position of item "Applications" of d to {490, 190}
    update d without registering applications
    delay 2 -- Finder writes .DS_Store lazily
    close w
  end tell
end run
EOF
[ -f "$MNT/.DS_Store" ] || { echo "Finder didn't save the window layout."; exit 1; }
rm -rf "$MNT/.fseventsd"
sync
hdiutil detach -quiet "$MNT"
hdiutil convert -quiet "$RW" -format UDZO -ov -o "$DMG"
rm -rf "$STAGE" "$WORK"

if [ -n "${SIGN_IDENTITY:-}" ]; then
  codesign --sign "$SIGN_IDENTITY" --timestamp "$DMG"
fi
if [ -n "${NOTARY_PROFILE:-}" ]; then
  xcrun notarytool submit "$DMG" --keychain-profile "$NOTARY_PROFILE" --wait
  xcrun stapler staple "$DMG"
fi

echo "Made $DMG. To publish:"
echo "  git tag v$VERSION && git push origin v$VERSION"
# Pushing the tag also starts the Windows installer's build, which makes the release if it's first.
echo "  gh release create v$VERSION $DMG --title \"Colonel $VERSION\" --generate-notes || gh release upload v$VERSION $DMG"
