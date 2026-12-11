<p align="center"><img src="docs/icon.png" width="128" alt="Colonel app icon: a pair of dog tags"></p>

<h1 align="center">Colonel</h1>

<p align="center">Emoji autocomplete for your whole Mac.</p>

<p align="center">
  <a href="https://github.com/ak-tr/colonel/releases/latest"><img src="https://img.shields.io/github/v/release/ak-tr/colonel?label=release" alt="Latest release"></a>
  <a href="https://github.com/ak-tr/colonel/releases"><img src="https://img.shields.io/github/downloads/ak-tr/colonel/total" alt="Downloads"></a>
  <img src="https://img.shields.io/badge/macOS-14%2B-blue?logo=apple" alt="macOS 14 or later">
  <img src="https://img.shields.io/badge/Swift-5.9-orange?logo=swift&amp;logoColor=white" alt="Swift 5.9">
  <a href="LICENSE"><img src="https://img.shields.io/github/license/ak-tr/colonel" alt="MIT licence"></a>
</p>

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
- **Save Copied Genmoji…** (macOS 15 or later): copy a Genmoji in Messages and this appears in the menu. Choose it and give the Genmoji a shortcode. Colonel pastes it, so it replaces what's on your clipboard. Messages, Notes and Mail get the Genmoji, and apps that only take pictures get an image.
- **Skipped Apps**: apps Colonel stays off in. **Disable in** in the menu adds the current app.

## Development

To build Colonel yourself or make a release, see [DEVELOPMENT.md](DEVELOPMENT.md).

## Credits

- Shortcodes: GitHub's [gemoji](https://github.com/github/gemoji) (MIT)
- Related words: [emojilib](https://github.com/muan/emojilib) by Mu-An Chiou (MIT)
- Other languages: [Unicode CLDR](https://cldr.unicode.org) (Unicode License v3)

Their licences are in `Resources`.

## Licence

[MIT](LICENSE)
