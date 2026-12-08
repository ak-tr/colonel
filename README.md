<p align="center"><img src="docs/icon.png" width="128" alt="Colonel app icon: a pair of dog tags"></p>

<h1 align="center">Colonel</h1>

<p align="center">Emoji autocomplete for your whole Mac.</p>

<p align="center"><img src="docs/hero.png" width="600" alt="Replying &quot;At ease, soldier :salu&quot; to &quot;What are my orders, Colonel Akif?&quot; opens a popup with the saluting face emoji selected"></p>

Type a colon and a few letters, like `:joy`, in almost any app. A popup shows matching emoji at your cursor. Pick one with the arrow keys and press Return or Tab, or press Esc to close it.

Colonel lives in the menu bar. It's off in Slack, Discord and GitHub Desktop, which have their own shortcode autocomplete.

## Install

1. Download `Colonel-x.y.z.dmg` from [Releases](../../releases/latest) and drag Colonel to Applications.
2. Open it, click **Allow** and turn Colonel on under **Accessibility**.
3. If it doesn't start working, quit it from the menu bar and open it again.

Requires macOS 14 Sonoma or later, on Apple silicon or Intel.

If macOS says it can't check the app for malicious software, that release wasn't notarized. Open **System Settings › Privacy & Security**, scroll down and click **Open Anyway** next to Colonel.

<p align="center"><img src="docs/welcome.png" width="420" alt="Welcome window asking for Accessibility"></p>

## Privacy

Colonel doesn't save what you type or connect to the internet. It only keeps a list of the emoji you used recently, so they show up first.

## Menu and settings

The menu-bar icon dims when Colonel is off in the current app.

<p align="center"><img src="docs/menu.png" alt="The menu in Messages, in Slack (skipped) and before permissions are granted"></p>

- **Show suggestions after** 1 to 4 letters. At 1, `:P` and `:D` open the popup.
- **Skin tone** for emoji that have one.
- **Include related emoji**: `:wow` finds 😮 and 🤩. It also searches in the other languages set on your Mac, so `:herz` and `:corazon` find ❤️. Languages typed with an input method, like Japanese or Chinese, aren't supported.
- **Open at login**.
- **Appearance**: Liquid Glass (macOS 26), Frosted or Solid, three sizes, a list or a grid, and the highlight colour.
- **Shortcodes**: your own, like `:shrug` for ¯\\\_(ツ)\_/¯.
- **Skipped Apps**: apps Colonel stays off in. **Disable in** in the menu adds the current app.

## Build from source

Needs Xcode 15 or later.

```bash
swift test
```

```bash
scripts/build.sh && open dist/Colonel.app
```

Builds are signed ad hoc unless you set `SIGN_IDENTITY`, so macOS asks for Accessibility again after each rebuild.

The code is three files in `Sources/Colonel`: `Shortcodes.swift` (spotting `:query` and ranking matches), `Colonel.swift` (the key watcher, popup placement and typing) and `Views.swift` (menu, settings, welcome window and popup).

## Making a release

```bash
SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)" NOTARY_PROFILE=colonel scripts/release.sh
```

This makes `dist/Colonel-<version>.dmg`, using the version in `VERSION`, and prints the `gh release create` command to upload it. Save the notary profile once with `xcrun notarytool store-credentials colonel`. Without the two variables the app is signed ad hoc and not notarized. The first run asks to let your terminal control Finder, which lays out the disk image window.

To change the icons or the disk image background, edit `assets/icon.svg`, `assets/menubar.svg` or `assets/dmg-background.svg` and run `scripts/make-icons.sh`.

## Credits

- Shortcodes: GitHub's [gemoji](https://github.com/github/gemoji) (MIT)
- Related words: [emojilib](https://github.com/muan/emojilib) by Mu-An Chiou (MIT)
- Other languages: [Unicode CLDR](https://cldr.unicode.org) (Unicode License v3), rebuilt with `scripts/make-languages.py`

Their licences are in `Resources`.

## Licence

[MIT](LICENSE)
