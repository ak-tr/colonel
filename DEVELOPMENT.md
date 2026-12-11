# Development

Colonel is two apps that share their data:

- `mac/`: the Mac app, in Swift.
- `windows/`: the Windows app, in C# with WinUI 3.
- `shared/data/`: the emoji, their shortcodes and words (`emoji.json`) and the words in other languages (`languages/`), bundled by both apps.
- `assets/`: the SVGs the icons are made from.
- `VERSION`: the version both apps are released under.

## Mac

### Build from source

Needs Xcode 15 or later.

```bash
swift test --package-path mac
```

```bash
mac/scripts/build.sh && open mac/dist/Colonel.app
```

Builds are signed ad hoc unless you set `SIGN_IDENTITY`, so macOS asks for Accessibility again after each rebuild.

The code is in `mac/Sources/Colonel`: `Shortcodes.swift` (spotting `:query` and ranking matches), `Colonel.swift` (the key watcher, popup placement and typing), `Views.swift` (menu, settings, welcome window and popup) and `Genmoji.swift` (saving and pasting Genmoji).

### Making a release

```bash
SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)" NOTARY_PROFILE=colonel mac/scripts/release.sh
```

This makes `mac/dist/Colonel-<version>.dmg`, using the version in `VERSION`, and prints the `gh release create` command to upload it. Save the notary profile once with `xcrun notarytool store-credentials colonel`. Without the two variables the app is signed ad hoc and not notarized. The first run asks to let your terminal control Finder, which lays out the disk image window.

To change the icons or the disk image background, edit `assets/icon.svg`, `assets/menubar.svg` or `assets/dmg-background.svg` and run `mac/scripts/make-icons.sh`.

## Windows

### Build from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Visual Studio is optional.

```powershell
dotnet test windows/Colonel.Tests
```

```powershell
dotnet build windows/Colonel
windows/Colonel/bin/x64/Debug/net10.0-windows10.0.19041.0/win-x64/Colonel.exe
```

Set `COLONEL_LOG=1` before starting it to log to `%TEMP%\colonel.log`. The log never records what's typed outside a shortcode. Settings are in `%LOCALAPPDATA%\Colonel\settings.json`, beside the emoji pictures Colonel draws for your screen.

The search is in `windows/Colonel.Core`, a port of `Shortcodes.swift` tested by `windows/Colonel.Tests`. The app is in `windows/Colonel`:

- `KeyWatcher.cs`: the keyboard and mouse hooks.
- `AppState.cs`: what each key does, and inserting the emoji.
- `TextAccess.cs`: finding the caret and selecting `:query` with UI Automation.
- `Typing.cs`: typing with `SendInput`.
- `PopupWindow.xaml` and `PopupView.xaml`: the popup.
- `Tray.cs`: the taskbar icon and its menu.
- `SettingsWindow.xaml` and `WelcomeWindow.xaml`: the two windows.
- `Prefs.cs` and `Startup.cs`: settings and open at login.
- `EmojiSupport.cs`: leaves out the emoji Windows' font can't draw.

### Making a release

Pushing a `v*` tag runs `.github/workflows/release-windows.yml`, which builds `Colonel-<version>-Setup.exe` and adds it to that tag's GitHub release, beside the Mac disk image.

To build the installer yourself, install [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`) and run:

```powershell
windows/scripts/release.ps1
```

This makes `windows/dist/Colonel-<version>-Setup.exe`, using the version in `VERSION`. To sign the app and the installer, set `SIGN_CERT` to a code-signing certificate (`.pfx`) and `SIGN_PASSWORD` to its password. Without them, SmartScreen warns people before the installer opens. The installer script is `windows/installer/Colonel.iss`.

To change the icons, edit `assets/icon.svg` or `assets/menubar.svg` and run `powershell -STA -File windows/scripts/make-icons.ps1`. It writes the app icon and the light, dark and dimmed taskbar icons to `windows/Colonel/Assets`.

## Shared data

To rebuild the words in other languages from a newer Unicode CLDR, change `CLDR` in `scripts/make-languages.py` and run it.
