#!/bin/bash
# Renders assets/*.svg into Resources/AppIcon.icns and Resources/MenuBarIcon.pdf.
# Needs rsvg-convert (brew install librsvg). Only run it after changing the SVGs.
set -euo pipefail
cd "$(dirname "$0")/.."

ICONSET=$(mktemp -d)/AppIcon.iconset
mkdir -p "$ICONSET"
for size in 16 32 128 256 512; do
  rsvg-convert -w $size -h $size assets/icon.svg -o "$ICONSET/icon_${size}x${size}.png"
  rsvg-convert -w $((size * 2)) -h $((size * 2)) assets/icon.svg -o "$ICONSET/icon_${size}x${size}@2x.png"
done
iconutil -c icns "$ICONSET" -o Resources/AppIcon.icns
rsvg-convert -f pdf assets/menubar.svg -o Resources/MenuBarIcon.pdf
echo "Wrote Resources/AppIcon.icns and Resources/MenuBarIcon.pdf"
