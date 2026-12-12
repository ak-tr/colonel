using System.Text.Json;
using System.Text.Json.Serialization;

namespace Colonel;

/// Settings, with the same names as the Mac app's (Prefs in Colonel.swift).
internal sealed record Settings
{
    public bool Enabled { get; init; } = true;
    public int MinLetters { get; init; } = 2;
    /// Apps Colonel is off in, by exe name. These have their own shortcodes.
    public string[] Skipped { get; init; } = ["slack.exe", "discord.exe", "githubdesktop.exe", "ms-teams.exe"];
    public bool Related { get; init; } = true;
    /// 0 for yellow, 1 light to 5 dark.
    public int SkinTone { get; init; }
    /// "acrylic" or "solid".
    public string Style { get; init; } = "acrylic";
    /// "small", "medium" or "large".
    public string Size { get; init; } = "medium";
    /// "list" or "grid".
    public string Layout { get; init; } = "list";
    /// "accent" (Windows' own), a colour's name, or "custom" for HighlightCustom.
    public string Highlight { get; init; } = "accent";
    /// "#RRGGBB".
    public string HighlightCustom { get; init; } = "";
    /// The user's own shortcodes, such as "shrug" for ¯\_(ツ)_/¯.
    public Dictionary<string, string> Custom { get; init; } = [];
    /// The shortcut that types the last emoji again, Ctrl+; at first: a virtual-key code (0 when it's off),
    /// its modifiers (1 Ctrl, 2 Alt, 4 Shift, 8 Win) and how Settings shows it. 0xBA is the ; key on a US layout.
    public int RepeatKey { get; init; } = 0xBA;
    public int RepeatMods { get; init; } = 1;
    public string RepeatLabel { get; init; } = "Ctrl+;";
    /// Recently picked shortcodes, newest first.
    public string[] Recent { get; init; } = [];
    /// Whether the welcome window has been seen.
    public bool Welcomed { get; init; }
}

/// Keeps Settings in %LOCALAPPDATA%\Colonel\settings.json. Any thread can read Current; changes go through Update.
internal static class Prefs
{
    private static readonly string path = Path.Combine(Folder, "settings.json");
    private static readonly JsonSerializerOptions json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // ¯\_(ツ)_/¯ as it is, not \u escapes
    };
    private static readonly object gate = new();
    private static volatile Settings current = Load();

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Colonel");

    public static Settings Current => current;

    /// After every change, on the thread that made it.
    public static event Action<Settings>? Changed;

    public static void Update(Func<Settings, Settings> change)
    {
        Settings next;
        lock (gate)
        {
            next = change(current);
            if (next == current) return;
            current = next;
        }
        Task.Run(Save);
        Changed?.Invoke(next);
    }

    public static void NoteUsed(string alias) =>
        Update(s => s with { Recent = [alias, .. s.Recent.Where(r => r != alias).Take(29)] });

    private static Settings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), json) ?? new Settings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Settings(); // none yet, or unreadable
        }
    }

    private static void Save()
    {
        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(path + ".new", JsonSerializer.Serialize(current, json));
                File.Move(path + ".new", path, overwrite: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"couldn't save settings: {e.Message}");
            }
        }
    }
}
