#!/bin/bash
# Renders ../assets/*.svg into Resources/AppIcon.icns, MenuBarIcon.pdf and DmgBackground.tiff.
# Needs rsvg-convert (brew install librsvg) and Google Chrome. Only run it after changing the SVGs.
set -euo pipefail
cd "$(dirname "$0")/.."
ASSETS=$(cd ../assets && pwd)

ICONSET=$(mktemp -d)/AppIcon.iconset
mkdir -p "$ICONSET"
for size in 16 32 128 256 512; do
  rsvg-convert -w $size -h $size "$ASSETS/icon.svg" -o "$ICONSET/icon_${size}x${size}.png"
  rsvg-convert -w $((size * 2)) -h $((size * 2)) "$ASSETS/icon.svg" -o "$ICONSET/icon_${size}x${size}@2x.png"
done
iconutil -c icns "$ICONSET" -o Resources/AppIcon.icns
rsvg-convert -f pdf "$ASSETS/menubar.svg" -o Resources/MenuBarIcon.pdf
echo "Wrote Resources/AppIcon.icns and Resources/MenuBarIcon.pdf"

# The disk image background uses web fonts, so Chrome renders it rather than rsvg-convert.
CHROME=${CHROME:-"/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"}
BG=$(mktemp -d)
for scale in 1 2; do
  "$CHROME" --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=$scale --window-size=660,400 \
    --virtual-time-budget=5000 --screenshot="$BG/$scale.png" "file://$ASSETS/dmg-background.svg" 2>/dev/null
done
tiffutil -cathidpicheck "$BG/1.png" "$BG/2.png" -out Resources/DmgBackground.tiff
echo "Wrote Resources/DmgBackground.tiff"
