#!/bin/bash
# Makes dist/Colonel-<version>.dmg to attach to a GitHub release.
#
# For a download that opens without a Gatekeeper warning, set both:
#   SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)"
#   NOTARY_PROFILE=colonel   # saved once with: xcrun notarytool store-credentials colonel
# Without them the app is signed ad hoc, and people have to allow it in System Settings.
set -euo pipefail
cd "$(dirname "$0")/.."

VERSION=$(cat VERSION)
DMG=dist/Colonel-$VERSION.dmg

scripts/build.sh
rm -f "$DMG"

STAGE=$(mktemp -d)
cp -R dist/Colonel.app "$STAGE/"
ln -s /Applications "$STAGE/Applications"
hdiutil create -quiet -volname Colonel -srcfolder "$STAGE" -ov -format UDZO "$DMG"
rm -rf "$STAGE"

if [ -n "${SIGN_IDENTITY:-}" ]; then
  codesign --sign "$SIGN_IDENTITY" --timestamp "$DMG"
fi
if [ -n "${NOTARY_PROFILE:-}" ]; then
  xcrun notarytool submit "$DMG" --keychain-profile "$NOTARY_PROFILE" --wait
  xcrun stapler staple "$DMG"
fi

echo "Made $DMG. To publish:"
echo "  git tag v$VERSION && git push origin v$VERSION"
echo "  gh release create v$VERSION $DMG --title \"Colonel $VERSION\" --generate-notes"
