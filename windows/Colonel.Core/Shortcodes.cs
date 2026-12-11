using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Colonel;

// A port of mac/Sources/Colonel/Shortcodes.swift. Keep the two in step.
// Swift's Character is one visible character; here that's a text element (a string), never a char.

/// Follows typed characters and knows when a `:shortcode` is being typed.
public sealed class ShortcodeTracker
{
    /// The letters after the colon, or null when no shortcode is being typed.
    public string? Query { get; private set; }
    /// Whether a colon typed now would start a shortcode (start of text or after whitespace).
    private bool atBoundary = true;

    /// Letters in any script, so :herz, :corazón and :сердце all work.
    public static bool IsQueryCharacter(string c)
    {
        if (c is "_" or "+" or "-") return true;
        if (c.Length == 0) return false;
        var r = Rune.GetRuneAt(c, 0);
        return Rune.IsLetter(r) || Rune.IsNumber(r);
    }

    /// The caret may have moved (click, arrow keys, app switch): forget everything.
    public void Reset()
    {
        Query = null;
        atBoundary = true;
    }

    /// The popup was dismissed or used: stop until the next word.
    public void Cancel()
    {
        Query = null;
        atBoundary = false;
    }

    /// One typed character (a text element).
    public void Type(string c)
    {
        if (Query is { } q)
        {
            if (IsQueryCharacter(c))
            {
                Query = q + c;
                return;
            }
            Query = null;
        }
        else if (c == ":" && atBoundary)
        {
            Query = "";
            return;
        }
        atBoundary = c.Length > 0 && Rune.IsWhiteSpace(Rune.GetRuneAt(c, 0));
    }

    public void Backspace()
    {
        if (Query is not { Length: > 0 } q)
        {
            // Deleted the colon itself, or text we never saw.
            Reset();
            return;
        }
        Query = q[..StringInfo.ParseCombiningCharacters(q)[^1]];
    }
}

public sealed record Emoji(string Alias, string Char)
{
    /// Everyday words for the emoji, such as "wow" for 😮 (emojilib) and "herz" for ❤️ (CLDR),
    /// folded with `EmojiSearch.Fold`. Only on its first alias.
    public string[] Keywords { get; init; } = [];
    /// Its short names in other languages, such as "rotes herz" for ❤️, folded. Only on its first alias.
    public string[] Names { get; init; } = [];

    /// The same emoji in a skin tone (1 light to 5 dark; 0 leaves it yellow), when it comes in skin tones.
    public Emoji Toned(int tone) => this with { Char = Toned(Char, tone) };

    public static string Toned(string text, int tone)
    {
        if (tone is < 1 or > 5) return text;
        var modifier = new Rune(0x1F3FA + tone);
        var scalars = text.EnumerateRunes().ToArray();
        // 🤝 between two people (🧑‍🤝‍🧑) takes its tone from them.
        bool TakesTone(Rune s) => IsModifierBase(s.Value) && !(s.Value == 0x1F91D && scalars.Length > 1);
        var people = scalars.Count(TakesTone);
        // Families (👨‍👩‍👧) don't come in skin tones; couples (👩‍❤️‍👨) and 🧑‍🤝‍🧑 do.
        if (!(people == 1 || (people == 2 && scalars.Any(s => s.Value is 0x2764 or 0x1F91D)))) return text;
        var output = new StringBuilder();
        Rune? last = null;
        foreach (var s in scalars)
        {
            if (s.Value == 0xFE0F && last == modifier) continue; // ☝️ becomes ☝🏽, not ☝🏽️
            output.Append(s.ToString());
            last = s;
            if (TakesTone(s))
            {
                output.Append(modifier.ToString());
                last = modifier;
            }
        }
        return output.ToString();
    }

    /// Unicode's Emoji_Modifier_Base, as of Unicode 15.1. .NET has no emoji properties, so this is
    /// read from ICU (which Swift uses on the Mac). Unicode 16 and 17 added none.
    private static readonly (int First, int Last)[] ModifierBases =
    [
        (0x261D, 0x261D), (0x26F9, 0x26F9), (0x270A, 0x270D), (0x1F385, 0x1F385), (0x1F3C2, 0x1F3C4),
        (0x1F3C7, 0x1F3C7), (0x1F3CA, 0x1F3CC), (0x1F442, 0x1F443), (0x1F446, 0x1F450), (0x1F466, 0x1F478),
        (0x1F47C, 0x1F47C), (0x1F481, 0x1F483), (0x1F485, 0x1F487), (0x1F48F, 0x1F48F), (0x1F491, 0x1F491),
        (0x1F4AA, 0x1F4AA), (0x1F574, 0x1F575), (0x1F57A, 0x1F57A), (0x1F590, 0x1F590), (0x1F595, 0x1F596),
        (0x1F645, 0x1F647), (0x1F64B, 0x1F64F), (0x1F6A3, 0x1F6A3), (0x1F6B4, 0x1F6B6), (0x1F6C0, 0x1F6C0),
        (0x1F6CC, 0x1F6CC), (0x1F90C, 0x1F90C), (0x1F90F, 0x1F90F), (0x1F918, 0x1F91F), (0x1F926, 0x1F926),
        (0x1F930, 0x1F939), (0x1F93C, 0x1F93E), (0x1F977, 0x1F977), (0x1F9B5, 0x1F9B6), (0x1F9B8, 0x1F9B9),
        (0x1F9BB, 0x1F9BB), (0x1F9CD, 0x1F9CF), (0x1F9D1, 0x1F9DD), (0x1FAC3, 0x1FAC5), (0x1FAF0, 0x1FAF8),
    ];

    private static bool IsModifierBase(int c) => ModifierBases.Any(r => c >= r.First && c <= r.Last);
}

public static class EmojiSearch
{
    /// Reads the bundled `[[alias, emoji, keyword…], …]` list (gemoji's aliases with emojilib's words),
    /// adding names and words from each `[[emoji, name, word…], …]` language file.
    public static List<Emoji> Load(string path, IEnumerable<string>? languages = null)
    {
        static List<List<string>> Read(string path)
        {
            try { return JsonSerializer.Deserialize<List<List<string>>>(File.ReadAllText(path)) ?? []; }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
        }
        var more = new Dictionary<string, (List<string> Names, List<string> Words)>();
        foreach (var row in (languages ?? Enumerable.Empty<string>()).SelectMany(Read).Where(r => r.Count >= 2))
        {
            var key = Plain(row[0]);
            if (!more.TryGetValue(key, out var entry)) more[key] = entry = ([], []);
            entry.Names.Add(Fold(row[1]));
            entry.Words.AddRange(row.Skip(2).Select(Fold));
        }
        var given = new HashSet<string>();
        var all = new List<Emoji>();
        foreach (var row in Read(path).Where(r => r.Count >= 2))
        {
            var extra = given.Add(Plain(row[1])) && more.TryGetValue(Plain(row[1]), out var e) ? e : default;
            all.Add(new Emoji(row[0], row[1])
            {
                Keywords = [.. row.Skip(2).Select(Fold), .. extra.Words ?? Enumerable.Empty<string>()],
                Names = [.. extra.Names ?? Enumerable.Empty<string>()],
            });
        }
        return all;
    }

    /// Lowercase without accents, so :corazon finds corazón, :coeur cœur and :fuss fuß.
    public static string Fold(string s)
    {
        var stripped = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) stripped.Append(c);
        }
        return stripped.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant()
            .Replace("œ", "oe").Replace("æ", "ae").Replace("ß", "ss");
    }

    private static string Plain(string emoji) => emoji.Replace("️", "");

    /// A country flag (two regional indicators, 🇬🇧) or a region's (🏴 with tags, 🏴󠁧󠁢󠁳󠁣󠁴󠁿).
    /// Not 🏳️‍🌈, 🏴‍☠️ or 🏁, which are ordinary emoji. Only on Windows, which draws no flags.
    public static bool IsFlag(string emoji) =>
        emoji.EnumerateRunes().Any(r => r.Value is (>= 0x1F1E6 and <= 0x1F1FF) or (>= 0xE0020 and <= 0xE007F));

    /// Shortcodes that are or start with the query, then (with `related`) emoji tagged with it as a
    /// word, so :herz finds ❤️ before :bosnia_herzegovina:. Then shortcodes containing it, emoji with
    /// a word starting with it and, from 4 letters, shortcodes one typo away (:thumsup). Within each
    /// group, recently used emoji come first, then those with the shortest name containing it
    /// ("katze" is 🐈, "rotes herz" ❤️). One row per emoji.
    public static List<Emoji> Matches(string query, IReadOnlyList<Emoji> all, IReadOnlyList<string>? recent = null,
                                      bool related = true, int limit = 8)
    {
        var q = Fold(query);
        if (q.Length == 0) return [];
        var order = new Dictionary<string, int>();
        for (var i = (recent?.Count ?? 0) - 1; i >= 0; i--) order[recent![i]] = i; // the first mention wins
        var qLength = Length(q);
        var ranked = new List<(int Tier, int Recent, int Name, int Index, Emoji Emoji)>();
        for (var index = 0; index < all.Count; index++)
        {
            var e = all[index];
            int tier;
            if (e.Alias == q) tier = 0;
            else if (e.Alias.StartsWith(q, StringComparison.Ordinal)) tier = 1;
            else if (related && e.Keywords.Contains(q)) tier = 2;
            else if (e.Alias.Contains(q, StringComparison.Ordinal)) tier = 3;
            else if (related && e.Keywords.Any(k => k.StartsWith(q, StringComparison.Ordinal))) tier = 4;
            else if (qLength >= 4 && OneTypoAway(q, e.Alias)) tier = 5;
            else continue;
            var name = e.Names.Where(n => n.Contains(q, StringComparison.Ordinal)).Select(Length).DefaultIfEmpty(int.MaxValue).Min();
            ranked.Add((tier, order.GetValueOrDefault(e.Alias, int.MaxValue), name, index, e));
        }
        ranked.Sort((a, b) => (a.Tier, a.Recent, a.Name, a.Index).CompareTo((b.Tier, b.Recent, b.Name, b.Index)));

        var seen = new HashSet<string>();
        return ranked.Select(r => r.Emoji).Where(e => seen.Add(e.Char)).Take(limit).ToList();
    }

    /// Whether `typed` is the start of `alias` with one letter wrong, missing, extra or swapped.
    public static bool OneTypoAway(string typed, string alias)
    {
        string[] t = Elements(typed), a = Elements(alias);
        for (var n = t.Length - 1; n <= t.Length + 1; n++)
        {
            if (n >= 0 && n <= a.Length && OneEdit(t, a[..n])) return true;
        }
        return false;
    }

    private static bool OneEdit(string[] x, string[] y)
    {
        var (s, l) = x.Length <= y.Length ? (x, y) : (y, x);
        if (l.Length - s.Length > 1) return false; // too far apart
        var i = Enumerable.Range(0, s.Length).Where(j => s[j] != l[j]).DefaultIfEmpty(-1).First();
        if (i < 0)
        {
            if (s.Length == l.Length) return false; // the same
            i = s.Length;
        }
        if (s.Length < l.Length) return s[i..].SequenceEqual(l[(i + 1)..]); // a letter missing or extra
        return s[(i + 1)..].SequenceEqual(l[(i + 1)..]) // a wrong letter
            || (i + 1 < s.Length && s[i] == l[i + 1] && s[i + 1] == l[i] && s[(i + 2)..].SequenceEqual(l[(i + 2)..])); // two swapped
    }

    /// The text elements (what Swift calls characters) of a string.
    private static string[] Elements(string s)
    {
        var list = new List<string>();
        var e = StringInfo.GetTextElementEnumerator(s);
        while (e.MoveNext()) list.Add(e.GetTextElement());
        return [.. list];
    }

    /// How many characters a person would count.
    public static int Length(string s) => new StringInfo(s).LengthInTextElements;
}
