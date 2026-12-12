<p align="center"><img src="docs/icon.png" width="128" alt="Colonel app icon: a pair of dog tags"></p>

<h1 align="center">Colonel</h1>

<p align="center">Emoji autocomplete for your whole Mac or PC.</p>

<p align="center">
  <a href="https://github.com/ak-tr/colonel/releases/latest"><img src="https://img.shields.io/github/v/release/ak-tr/colonel?label=release" alt="Latest release"></a>
  <a href="https://github.com/ak-tr/colonel/releases"><img src="https://img.shields.io/github/downloads/ak-tr/colonel/total" alt="Downloads"></a>
  <img src="https://img.shields.io/badge/macOS-14%2B-blue?logo=apple" alt="macOS 14 or later">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-blue" alt="Windows 10 or 11">
  <img src="https://img.shields.io/badge/Swift-5.9-orange?logo=swift&amp;logoColor=white" alt="Swift 5.9">
  <img src="https://img.shields.io/badge/C%23-.NET%2010-purple?logo=dotnet&amp;logoColor=white" alt="C# on .NET 10">
  <a href="LICENSE"><img src="https://img.shields.io/github/license/ak-tr/colonel" alt="MIT licence"></a>
</p>

<p align="center"><img src="docs/mac/hero.png" width="600" alt="Replying &quot;At ease, soldier :salu&quot; to &quot;What are my orders, Colonel Akif?&quot; opens a popup with the saluting face emoji selected"></p>

Type a colon and a few letters, like `:joy`, in almost any app. A popup shows matching emoji at your cursor. Pick one with the arrow keys and press Return or Tab, or press Esc to close it.

Colonel lives in the menu bar on a Mac and in the taskbar on Windows. It's off in Slack, Discord and GitHub Desktop, which have their own shortcode autocomplete, and in Microsoft Teams on Windows.

## Install

### Mac

1. Download `Colonel-x.y.z.dmg` from [Releases](../../releases/latest) and drag Colonel to Applications.
2. Open it, click **Allow** and turn Colonel on under **Accessibility**.
3. If it doesn't start working, quit it from the menu bar and open it again.

Requires macOS 14 Sonoma or later, on Apple silicon or Intel.

If macOS says it can't check the app for malicious software, that release wasn't notarized. Open **System Settings › Privacy & Security**, scroll down and click **Open Anyway** next to Colonel.

<p align="center"><img src="docs/mac/welcome.png" width="420" alt="Welcome window asking for Accessibility"></p>

### Windows

1. Download `Colonel-x.y.z-Setup.exe` from [Releases](../../releases/latest) and open it. It installs for your account only, so it doesn't ask for an administrator.
2. If Windows says it protected your PC, the installer isn't signed. Click **More info**, then **Run anyway**.
3. Colonel's icon is under **^** by the clock. Drag it onto the taskbar to keep it in view.

Requires Windows 10 version 1809 or later, or Windows 11. Arm PCs run it through Windows 11's emulation. To remove it, go to **Settings › Apps › Installed apps**.

<p align="center"><img src="docs/windows/welcome.png" width="380" alt="Welcome window saying Colonel is in the taskbar, with an Open at login switch"></p>

## Features

Features marked *macOS only* rely on something only Apple's platforms have.

### Related emoji

Turn on **Include related emoji** in Settings to search by everyday words as well as shortcodes. `:wow` finds 🤩 and 😮.

| Mac | Windows |
| :---: | :---: |
| <img src="docs/mac/related.png" width="400" alt="Typing :wow on a Mac shows star-struck and open-mouth faces under the heading Related to wow"> | <img src="docs/windows/related.png" width="400" alt="Typing :wow on Windows shows the same faces in an acrylic popup"> |

### Other languages

Related emoji also searches in the other languages set on your computer, so `:fuego` finds 🔥 and `:katze` finds 🐈. On Windows these are the languages in **Settings › Time & language › Language & region**. Languages typed with an input method, like Japanese or Chinese, aren't supported.

<p align="center"><img src="docs/mac/languages.png" width="440" alt="Typing :fuego after a Spanish sentence shows the fire emoji first"></p>

### Typos

Once you've typed four letters, a shortcode with one letter wrong still matches, so `:thumsup` finds 👍.

### Skin tone

Pick a skin tone in Settings and every emoji that has one uses it.

### Recent emoji first

Emoji you've used lately move to the top of the list.

### Repeat the last emoji

Press ⌃; on a Mac or Ctrl+; on Windows to type the last emoji you used again. Hold it down to keep going. Change the shortcut or turn it off in **Settings › General**.

### Your own shortcodes

Add shortcodes for any text in **Settings › Shortcodes**, like `:shrug` for ¯\\\_(ツ)\_/¯.

### Genmoji

*macOS 15 or later only.* Copy a Genmoji in Messages and **Save Copied Genmoji…** appears in Colonel's menu. Give it a shortcode and it shows up in the popup with everything else.

| Save it | Use it |
| :---: | :---: |
| <img src="docs/mac/genmoji-save.png" width="360" alt="Popover with a cat Genmoji, its description and the shortcode :inky:"> | <img src="docs/mac/genmoji-use.png" width="440" alt="Typing :in shows the saved cat Genmoji first, above innocent and other emoji"> |

Colonel pastes a Genmoji, so it replaces what's on your clipboard. Messages, Notes and Mail get the Genmoji, and apps that only take pictures get an image.

### Appearance

Choose the popup's style, size, layout and highlight colour in **Settings › Appearance**. Liquid Glass is *macOS 26 or later only*. On older versions it looks frosted.

| Liquid Glass | Grid | Solid, small |
| :---: | :---: | :---: |
| <img src="docs/mac/look-liquid-glass.png" width="260" alt="The popup as a glass list over a colourful background"> | <img src="docs/mac/look-grid.png" width="260" alt="The popup as a grid of hearts with a purple highlight"> | <img src="docs/mac/look-solid.png" width="260" alt="A small solid popup with an orange highlight"> |

On Windows the styles are Acrylic, like Windows' own menus, and Solid. The highlight follows your Windows accent colour unless you pick another.

| Acrylic | Grid | Solid, small |
| :---: | :---: | :---: |
| <img src="docs/windows/look-acrylic.png" width="260" alt="The Windows popup as an acrylic list over a colourful background"> | <img src="docs/windows/look-grid.png" width="260" alt="The Windows popup as a grid of hearts with a purple ring around the first"> | <img src="docs/windows/look-solid.png" width="260" alt="A small solid Windows popup with an orange highlight"> |

### Skipped apps

Colonel stays off in apps with their own shortcodes, like Slack, Discord and GitHub Desktop. Turn it off anywhere else with **Disable in** in the menu, or in **Settings › Skipped Apps**.

### Times and links

A colon only starts a shortcode at the start of a line or after a space, so `12:30` and `https://` never open the popup.

### On Windows

- Windows has no flag emoji, so Colonel doesn't offer them.
- Windows 10's emoji font is older than Windows 11's. Colonel leaves out the emoji it can't draw, such as 🫡.
- Colonel can't see typing in apps running as administrator.

## Privacy

Colonel doesn't save what you type or connect to the internet. It only keeps a list of the emoji you used recently, so they show up first.

## Menu and settings

The menu-bar icon dims when Colonel is off in the current app.

| In Messages | In Slack, which is skipped | Before you allow access |
| :---: | :---: | :---: |
| <img src="docs/mac/menu-messages.png" width="260" alt="Menu with Enabled checked and Disable in Messages highlighted"> | <img src="docs/mac/menu-skipped.png" width="260" alt="Menu with Disable in Slack checked, noting Slack has its own shortcodes"> | <img src="docs/mac/menu-permissions.png" width="260" alt="Menu saying Colonel can't see typing yet, with Allow Access highlighted"> |

On Windows, click Colonel's icon in the taskbar for the same menu. The icon dims in the same way.

<p align="center"><img src="docs/windows/menu.png" width="250" alt="Windows menu with Enabled checked and Disable in Notepad highlighted"></p>

Settings also has **Show suggestions after** 1 to 4 letters (at 1, `:P` and `:D` open the popup) and **Open at login**.

| General | Appearance |
| :---: | :---: |
| <img src="docs/windows/settings-general.png" width="400" alt="Windows Settings window on General, with suggestions after 2 letters, skin tone, related emoji and open at login"> | <img src="docs/windows/settings-appearance.png" width="400" alt="Windows Settings window on Appearance, with a preview of the popup and its style, size, layout and highlight"> |

## Development

To build Colonel yourself or make a release, see [DEVELOPMENT.md](DEVELOPMENT.md).

## Credits

- Shortcodes: GitHub's [gemoji](https://github.com/github/gemoji) (MIT)
- Related words: [emojilib](https://github.com/muan/emojilib) by Mu-An Chiou (MIT)
- Other languages: [Unicode CLDR](https://cldr.unicode.org) (Unicode License v3)

Their licences are in `shared/data`.

## Licence

[MIT](LICENSE)
