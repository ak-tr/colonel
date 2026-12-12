using System.Globalization;
using Microsoft.UI.Dispatching;
using static Colonel.Native;

namespace Colonel;

/// The app's state, the keyboard watcher and the popup, as AppState in Colonel.swift.
/// Key presses arrive on the hook thread, clicks in the popup on the UI thread and lookups finish on the
/// thread pool, so everything below the lock is touched only while holding it.
internal sealed class AppState
{

    private readonly object gate = new();
    private readonly ShortcodeTracker tracker = new();
    /// Every emoji, less those this Windows can't draw once that's known.
    private List<Emoji> emoji;
    private readonly DispatcherQueue ui;
    private readonly PopupWindow popup;
    /// The last app the user was typing in (never Colonel itself or the taskbar).
    private AppInfo? frontApp;
    // What the popup shows.
    private List<Emoji> matches = [];
    private int selection;
    private string query = "";
    private bool showing;
    private int session;
    private RECT popupBounds;
    private PopupLook look = PopupLook.From(Prefs.Current);

    /// The app in front changed, or whether Colonel is on in it. On the UI thread.
    public event Action? Changed;

    public AppState(DispatcherQueue ui)
    {
        this.ui = ui;
        var data = Path.Combine(AppContext.BaseDirectory, "data");
        // Windows has no flag emoji: 🇬🇧 shows as "GB".
        emoji = EmojiSearch.Load(Path.Combine(data, "emoji.json"), Languages(data).Select(l => l.Path))
            .Where(e => !EmojiSearch.IsFlag(e.Char)).ToList();
        popup = new PopupWindow(this);
        Task.Run(() =>
        {
            var drawable = EmojiSupport.Filter(emoji);
            lock (gate) emoji = drawable;
            EmojiImages.DrawAll(drawable.Select(e => e.Char));
        });
        frontApp = Apps.OfWindow(GetForegroundWindow());
        Prefs.Changed += settings =>
        {
            if (!settings.Enabled) lock (gate) DismissLocked();
            ui.TryEnqueue(() =>
            {
                popup.SetLook(PopupLook.From(settings));
                Changed?.Invoke();
            });
        };
        _ = new KeyWatcher(this); // its thread keeps it alive
    }

    /// Set by Settings while it records a new repeat shortcut. The next shortcut pressed goes to it instead of
    /// the app, as a virtual-key code, modifiers and a label; Esc sends a key of 0.
    public volatile Action<int, int, string>? Recording;

    public bool ActiveInFrontApp => Prefs.Current is { Enabled: true } s && !s.Skipped.Contains(frontApp?.Exe ?? "");
    public AppInfo? FrontApp => frontApp;

    public void SetSkipped(string exe, bool skip) =>
        Prefs.Update(s => s with { Skipped = [.. s.Skipped.Where(e => e != exe), .. skip ? [exe] : Array.Empty<string>()] });

    /// What already uses a shortcode, if anything: an emoji or your own text.
    public string? Owner(string name)
    {
        lock (gate)
        {
            return emoji.FirstOrDefault(e => e.Alias == name)?.Char ?? Prefs.Current.Custom.GetValueOrDefault(name);
        }
    }

    /// The bundled language files for the languages in Settings › Time & language › Language & region.
    public static List<(string Code, string Path)> Languages(string data)
    {
        var found = new List<(string, string)>();
        foreach (var id in Windows.System.UserProfile.GlobalizationPreferences.Languages)
        {
            string code;
            try { code = new CultureInfo(id).TwoLetterISOLanguageName; }
            catch (CultureNotFoundException) { continue; }
            if (code is "nb" or "nn") code = "no"; // CLDR files Norwegian under "no"
            var path = Path.Combine(data, "languages", code + ".json");
            if (File.Exists(path) && found.All(f => f.Item1 != code)) found.Add((code, path));
        }
        return found;
    }

    // MARK: Events from the hooks

    /// Runs everything a key press runs once, on the hook thread, before the hooks go in.
    public void WarmUp()
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var t = new ShortcodeTracker();
        foreach (var c in ":joy") t.Type(c.ToString());
        _ = EmojiSearch.Matches(t.Query!, emoji, Prefs.Current.Recent);
        _ = EmojiSearch.Fold("joy");
        _ = KeyWatcher.Characters('A', 0x1E, false);
        _ = StringInfo.GetTextElementEnumerator("a").MoveNext();
        lock (gate) { }
        Task.Run(TextAccess.FocusedIsPassword); // UI Automation starts slowly too
        Log.Write($"warmed up in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
    }

    /// The modifiers held, as Settings.RepeatMods stores them.
    private static int Modifiers() =>
        (Down(VK_CONTROL) ? 1 : 0) | (Down(VK_MENU) ? 2 : 0) | (Down(VK_SHIFT) ? 4 : 0) | (Down(VK_LWIN) || Down(VK_RWIN) ? 8 : 0);

    /// Such as "Ctrl+;" or "Ctrl+Alt+F5".
    private static string ShortcutLabel(int vk, uint scan, int mods)
    {
        var parts = new List<string>();
        if ((mods & 1) != 0) parts.Add("Ctrl");
        if ((mods & 2) != 0) parts.Add("Alt");
        if ((mods & 4) != 0) parts.Add("Shift");
        if ((mods & 8) != 0) parts.Add("Win");
        var text = KeyWatcher.Characters(vk, scan, false);
        string key;
        if (vk is >= 0x70 and <= 0x87) key = $"F{vk - 0x6F}";
        else if (vk == VK_SPACE) key = "Space";
        else if (text is { Length: > 0 } && !char.IsWhiteSpace(text[0]) && !char.IsControl(text[0])) key = text.ToUpperInvariant();
        else
        {
            var name = new char[32];
            var length = GetKeyNameTextW((int)(scan << 16), name, name.Length);
            key = length > 0 ? new string(name, 0, length) : $"Key {vk}";
        }
        parts.Add(key);
        return string.Join("+", parts);
    }

    private static bool IsModifier(int vk) => vk is VK_SHIFT or VK_LSHIFT or VK_RSHIFT or VK_CONTROL or VK_LCONTROL
        or VK_RCONTROL or VK_MENU or VK_LMENU or VK_RMENU or VK_LWIN or VK_RWIN or VK_CAPITAL;

    /// Runs on the hook thread for every key press. Returning true swallows the key.
    public bool HandleKey(int vk, uint scan)
    {
        if (IsModifier(vk)) return false;
        if (Recording is { } record)
        {
            var held = Modifiers();
            if (vk == VK_ESCAPE && held == 0)
            {
                Recording = null;
                record(0, 0, "");
            }
            // Ctrl, Alt or Win, so plain typing never sets it off.
            else if ((held & 0b1011) != 0)
            {
                Recording = null;
                record(vk, held, ShortcutLabel(vk, scan, held));
            }
            return true;
        }
        lock (gate)
        {
            if (!ActiveInFrontApp)
            {
                DismissLocked();
                return false;
            }
            var settings = Prefs.Current;
            if (vk == settings.RepeatKey && Modifiers() == settings.RepeatMods)
            {
                DismissLocked();
                RepeatLocked(settings);
                return true;
            }
            bool control = Down(VK_CONTROL), alt = Down(VK_MENU);
            // AltGr is Ctrl+Alt to Windows, but it types letters (@, €, ł) on many layouts.
            var altGr = control && Down(VK_RMENU);
            if (Down(VK_LWIN) || Down(VK_RWIN) || ((control || alt) && !altGr))
            {
                DismissLocked();
                return false;
            }

            // While the popup shows matches, it owns these keys.
            if (showing)
            {
                var count = matches.Count;
                var grid = look.Grid;
                switch (vk)
                {
                    case VK_UP when count > 0:
                        Move(grid ? -PopupLook.Columns : -1);
                        return true;
                    case VK_DOWN when count > 0:
                        Move(grid ? PopupLook.Columns : 1);
                        return true;
                    case VK_LEFT when count > 0 && grid:
                        Move(-1);
                        return true;
                    case VK_RIGHT when count > 0 && grid:
                        Move(1);
                        return true;
                    case VK_RETURN or VK_TAB when count > 0:
                        InsertLocked(selection);
                        return true;
                    case VK_ESCAPE:
                        tracker.Cancel();
                        HideLocked();
                        return true;
                }
            }

            var wasTracking = tracker.Query != null;
            switch (vk)
            {
                case VK_BACK:
                    tracker.Backspace();
                    break;
                case VK_RETURN or VK_TAB:
                    tracker.Type("\n");
                    break;
                case VK_LEFT or VK_RIGHT or VK_UP or VK_DOWN or VK_HOME or VK_END or VK_PRIOR or VK_NEXT or VK_DELETE or VK_ESCAPE:
                    tracker.Reset();
                    break;
                default:
                    if (KeyWatcher.Characters(vk, scan, altGr) is { } text)
                    {
                        var e = StringInfo.GetTextElementEnumerator(text);
                        while (e.MoveNext()) tracker.Type(e.GetTextElement());
                    }
                    else
                    {
                        tracker.Reset(); // a dead key: the letter after it becomes one we can't see
                    }
                    break;
            }
            if (!wasTracking && tracker.Query != null)
            {
                // A shortcode just started: make sure this isn't a password field. That's slow, so not here.
                Task.Run(CheckPassword);
            }
            UpdateLocked();
            if (wasTracking || tracker.Query != null) Log.Write($"query {tracker.Query ?? "(none)"}, showing {showing}, in {frontApp?.Exe}");
            return false;
        }
    }

    /// Runs on the hook thread for every click.
    public void HandleClick(POINT point)
    {
        lock (gate)
        {
            if (showing && popupBounds.Contains(point)) return;
            DismissLocked();
        }
    }

    public void ForegroundChanged(nint window)
    {
        var app = Apps.OfWindow(window);
        Log.Write($"foreground: {app?.Exe ?? "(taskbar or Colonel)"}");
        lock (gate)
        {
            if (app != null) frontApp = app;
            DismissLocked();
        }
        ui.TryEnqueue(() => Changed?.Invoke());
    }

    // MARK: From the popup

    public void Pick(int index)
    {
        lock (gate) InsertLocked(index);
    }

    public void SetPopupBounds(RECT bounds)
    {
        lock (gate) popupBounds = bounds;
    }

    // MARK: Popup

    private void CheckPassword()
    {
        if (!TextAccess.FocusedIsPassword()) return;
        Log.Write("password field: stopped");
        lock (gate)
        {
            if (tracker.Query == null) return;
            tracker.Cancel();
            HideLocked();
        }
    }

    /// A list wraps around; a grid stops at its edges.
    private void Move(int by)
    {
        selection = look.Grid ? Math.Clamp(selection + by, 0, matches.Count - 1) : (selection + by + matches.Count) % matches.Count;
        Push(fresh: false);
    }

    private void UpdateLocked()
    {
        var settings = Prefs.Current;
        if (tracker.Query is not { } q || EmojiSearch.Length(q) < settings.MinLetters)
        {
            HideLocked();
            return;
        }
        if (query != q) selection = 0;
        query = q;
        look = PopupLook.From(settings);
        // Your own shortcodes go first, so they win ties.
        var mine = settings.Custom.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => new Emoji(c.Key, c.Value));
        matches = EmojiSearch.Matches(q, (Emoji[])[.. mine, .. emoji], settings.Recent, settings.Related, look.Limit)
            .Select(e => e.Toned(settings.SkinTone)).ToList();
        var fresh = !showing;
        if (fresh) session++;
        showing = true;
        Push(fresh);
    }

    /// Sends what to show to the popup. A fresh popup looks up the caret first.
    private void Push(bool fresh)
    {
        var folded = EmojiSearch.Fold(query);
        // Every match came from words, so none of the shortcodes contain what was typed.
        var allRelated = !matches.Any(m => m.Alias.Contains(folded)) && matches.Any(m => m.Keywords.Any(k => k.StartsWith(folded)));
        var content = new PopupContent(query, [.. matches], selection, allRelated);
        var id = session;
        ui.TryEnqueue(() => popup.Show(content, id, fresh));
    }

    private void HideLocked()
    {
        if (!showing) return;
        showing = false;
        popupBounds = default;
        ui.TryEnqueue(popup.Hide);
    }

    private void DismissLocked()
    {
        tracker.Reset();
        HideLocked();
    }

    // MARK: Inserting

    /// Types the last emoji used again, for the repeat shortcut. Holding the shortcut repeats it.
    private void RepeatLocked(Settings settings)
    {
        if (settings.Recent.FirstOrDefault() is not { } alias) return;
        // Your own shortcodes first, as in the popup.
        var found = settings.Custom.TryGetValue(alias, out var text) ? new Emoji(alias, text) : emoji.FirstOrDefault(e => e.Alias == alias);
        if (found == null) return;
        var typed = found.Toned(settings.SkinTone).Char;
        // After the hook returns, and not into a password field (that check is slow, so not on the hook thread).
        Task.Run(() =>
        {
            if (TextAccess.FocusedIsPassword()) return;
            Typing.Replace(0, typed);
        });
    }

    private void InsertLocked(int index)
    {
        if (index < 0 || index >= matches.Count || tracker.Query is not { } q) return;
        var chosen = matches[index];
        tracker.Reset(); // emoji can follow emoji: ":joy::joy:"
        HideLocked();
        // After the hook returns, so the swallowed key is fully gone first.
        Task.Run(() =>
        {
            Prefs.NoteUsed(chosen.Alias);
            // Typing over the selected ":query" is the fewest keys, so the swap shows as one change.
            // Apps that won't select it get deletes.
            var selected = TextAccess.ReplaceBeforeCaret(":" + q, () => Typing.Replace(0, chosen.Char, waitForScreen: false));
            if (!selected) Typing.Replace(EmojiSearch.Length(q) + 1, chosen.Char);
            Log.Write($"inserted :{chosen.Alias}: by {(selected ? "selecting" : "deleting")}");
        });
    }
}
