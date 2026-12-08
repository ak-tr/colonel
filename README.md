<p align="center"><img src="docs/icon.png" width="128" alt="Colonel app icon: a pair of dog tags"></p>

<h1 align="center">Colonel</h1>

<p align="center">Emoji autocomplete for your whole Mac.</p>

<p align="center"><img src="docs/hero.png" width="600" alt="Replying &quot;At ease, soldier :salu&quot; to &quot;What are my orders, Colonel Akif?&quot; opens a popup with the saluting face emoji selected"></p>

Type a colon and a couple of letters, like `:joy`, in Messages, Notes, Safari or almost any other app. A small popup appears at your text cursor. Use the arrow keys to pick, Return or Tab to insert, Esc to close. A typo like `:thumsup` still finds 👍.

Colonel lives in the menu bar and has no Dock icon. It stays out of apps that already have their own shortcode autocomplete (Slack, Discord, GitHub Desktop), and you can change that list.

## Install

1. Download `Colonel-x.y.z.dmg` from [Releases](../../releases/latest) and drag Colonel to Applications.
2. Open it, click **Allow** and turn Colonel on under **Accessibility**. Colonel uses it to notice when you type a colon, find your text cursor and type the emoji in for you.
3. If Colonel doesn't start working after you allow it, quit it from the menu bar and open it again.

Requires macOS 14 Sonoma or later, on Apple silicon or Intel.

If macOS says it can't check the app for malicious software, that release wasn't notarized. Open **System Settings › Privacy & Security**, scroll down and click **Open Anyway** next to Colonel.

<p align="center"><img src="docs/welcome.png" width="420" alt="Welcome window asking for Accessibility"></p>

## Privacy

Colonel reads keystrokes only to spot a colon followed by letters. It doesn't keep or log what you type, it stays silent in password fields, and it makes no network connections. The only thing it stores is a short list of the emoji you picked recently, so they can rank first.

## Menu and settings

The menu-bar icon dims when Colonel is off in the current app.

<p align="center"><img src="docs/menu.png" alt="The menu in Messages, in Slack (skipped) and before permissions are granted"></p>

- **Show suggestions after** 1 to 4 letters. The default, 2, keeps `:P` and `:D` from opening the popup.
- **Skin tone**: 👋 to 👋🏿. Emoji that come in skin tones use the one you pick.
- **Include related emoji**: `:wow` also finds 😮 and 🤩, not only shortcodes with "wow" in them. It also searches in the other languages on your Mac (System Settings › General › Language & Region), so `:herz`, `:corazon` and `:сердце` find ❤️. Languages typed with an input method, such as Japanese or Chinese, aren't covered. On by default.
- **Open at login**.
- **Appearance**: Liquid Glass (macOS 26), Frosted or Solid; small, medium or large; a list or a grid of emoji; and the highlight colour.
- **Shortcodes**: make your own, such as `:shrug` for ¯\\\_(ツ)\_/¯ or `:lgtm` for 👍✅. Yours come before the built-in ones.
- **Skipped Apps**: add any app with +, or choose **Disable in** *app name* from the menu.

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

This writes `dist/Colonel-<version>.dmg` and prints the `gh release create` command that uploads it. The version comes from the `VERSION` file. Save the notary profile once with `xcrun notarytool store-credentials colonel`. Without the two variables the script still works, but the app is signed ad hoc and not notarized. Finder lays out the disk image window, so the first run asks to let your terminal control Finder.

To change the icons or the disk image background, edit `assets/icon.svg`, `assets/menubar.svg` or `assets/dmg-background.svg` and run `scripts/make-icons.sh`.

## Credits

Emoji names come from GitHub's [gemoji](https://github.com/github/gemoji), MIT licensed (see `Resources/gemoji-LICENSE`). Related words come from Mu-An Chiou's [emojilib](https://github.com/muan/emojilib), MIT licensed (see `Resources/emojilib-LICENSE`). Words in other languages come from [Unicode CLDR](https://cldr.unicode.org) annotations, under the Unicode License v3 (see `Resources/unicode-LICENSE`); `scripts/make-languages.py` rebuilds them.

## Licence

[MIT](LICENSE)
