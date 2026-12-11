# Development

## Build from source

Needs Xcode 15 or later.

```bash
swift test
```

```bash
scripts/build.sh && open dist/Colonel.app
```

Builds are signed ad hoc unless you set `SIGN_IDENTITY`, so macOS asks for Accessibility again after each rebuild.

The code is in `Sources/Colonel`: `Shortcodes.swift` (spotting `:query` and ranking matches), `Colonel.swift` (the key watcher, popup placement and typing), `Views.swift` (menu, settings, welcome window and popup) and `Genmoji.swift` (saving and pasting Genmoji).

## Making a release

```bash
SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)" NOTARY_PROFILE=colonel scripts/release.sh
```

This makes `dist/Colonel-<version>.dmg`, using the version in `VERSION`, and prints the `gh release create` command to upload it. Save the notary profile once with `xcrun notarytool store-credentials colonel`. Without the two variables the app is signed ad hoc and not notarized. The first run asks to let your terminal control Finder, which lays out the disk image window.

To change the icons or the disk image background, edit `assets/icon.svg`, `assets/menubar.svg` or `assets/dmg-background.svg` and run `scripts/make-icons.sh`.

To rebuild the words in other languages from a newer Unicode CLDR, change `CLDR` in `scripts/make-languages.py` and run it.
