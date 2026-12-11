using System.Globalization;
using System.Runtime.CompilerServices;
using Xunit;

namespace Colonel.Tests;

// The same cases as mac/Tests/ColonelTests/ShortcodeTests.swift, so both apps behave alike.
public class ShortcodeTests
{
    private static string? Typed(string text)
    {
        var t = new ShortcodeTracker();
        var e = StringInfo.GetTextElementEnumerator(text);
        while (e.MoveNext())
        {
            var c = e.GetTextElement();
            if (c == "⌫") t.Backspace(); else t.Type(c);
        }
        return t.Query;
    }

    private static void TypeAll(ShortcodeTracker t, string text)
    {
        foreach (var c in text) t.Type(c.ToString());
    }

    private static List<string> Chars(IEnumerable<Emoji> r) => r.Select(e => e.Char).ToList();

    [Fact]
    public void StartsAfterWhitespaceOrAtStart()
    {
        Assert.Equal("smi", Typed(":smi"));
        Assert.Equal("joy", Typed("see you :joy"));
        Assert.Equal("+1", Typed("line one\n:+1"));
        Assert.Equal("corazón", Typed(":corazón"));
        Assert.Equal("сердце", Typed(":сердце"));
    }

    [Fact]
    public void IgnoresTimesAndURLs()
    {
        Assert.Null(Typed("12:30"));
        Assert.Null(Typed("http://example"));
        Assert.Null(Typed("note:joy"));
    }

    [Fact]
    public void SpaceAndPunctuationEndIt()
    {
        Assert.Null(Typed(":joy "));
        Assert.Null(Typed(":joy:"));
        Assert.Null(Typed(":)"));
    }

    [Fact]
    public void BackspaceEditsTheQuery()
    {
        Assert.Equal("joy", Typed(":joyx⌫"));
        Assert.Equal("", Typed(":j⌫"));
        Assert.Null(Typed(":⌫"));
    }

    [Fact]
    public void CancelWaitsForTheNextWord()
    {
        var t = new ShortcodeTracker();
        TypeAll(t, ":joy");
        t.Cancel();
        TypeAll(t, "x:a");
        Assert.Null(t.Query);
        TypeAll(t, " :a");
        Assert.Equal("a", t.Query);
    }

    [Fact]
    public void Ranking()
    {
        Emoji[] all =
        [
            new("joy_cat", "😹"),
            new("overjoyed", "🥹"),
            new("joy", "😂"),
            new("joystick", "🕹️"),
            new("tears_of_joy", "😂"),
        ];
        Assert.Equal(new[] { "😂", "😹", "🕹️", "🥹" }, Chars(EmojiSearch.Matches("joy", all)));
        Assert.Equal(new[] { "😂", "🕹️", "😹", "🥹" }, Chars(EmojiSearch.Matches("JOY", all, recent: ["joystick"])));
        Assert.Equal(2, EmojiSearch.Matches("joy", all, limit: 2).Count);
        Assert.Empty(EmojiSearch.Matches("", all));
    }

    [Fact]
    public void RelatedComeAfterShortcodes()
    {
        Emoji[] all =
        [
            new("open_mouth", "😮") { Keywords = ["surprise", "wow"] },
            new("wowzers", "🤠"),
            new("hushed", "😯") { Keywords = ["wowza"] },
        ];
        Assert.Equal(new[] { "🤠", "😮", "😯" }, Chars(EmojiSearch.Matches("wow", all)));
        Assert.Equal(new[] { "🤠" }, Chars(EmojiSearch.Matches("wow", all, related: false)));
    }

    [Fact]
    public void SkinTones()
    {
        Assert.Equal("👍🏽", Emoji.Toned("👍", 3));
        Assert.Equal("☝🏻", Emoji.Toned("☝️", 1));
        Assert.Equal("🏃🏿‍♀️", Emoji.Toned("🏃‍♀️", 5));
        Assert.Equal("🧑🏼‍🤝‍🧑🏼", Emoji.Toned("🧑‍🤝‍🧑", 2));
        Assert.Equal("🤝🏾", Emoji.Toned("🤝", 4));
        Assert.Equal("👨‍👩‍👧", Emoji.Toned("👨‍👩‍👧", 3));
        Assert.Equal("😂", Emoji.Toned("😂", 3));
        Assert.Equal("👍", Emoji.Toned("👍", 0));
        Assert.Equal("👍🏽✅", Emoji.Toned("👍✅", 3));
    }

    [Fact]
    public void OneTypo()
    {
        Assert.True(EmojiSearch.OneTypoAway("thumsup", "thumbsup")); // missing
        Assert.True(EmojiSearch.OneTypoAway("thummbs", "thumbsup")); // extra
        Assert.True(EmojiSearch.OneTypoAway("thunbs", "thumbsup")); // wrong
        Assert.True(EmojiSearch.OneTypoAway("htumbs", "thumbsup")); // swapped
        Assert.False(EmojiSearch.OneTypoAway("thmbsp", "thumbsup"));
        Assert.False(EmojiSearch.OneTypoAway("tada", "rocket"));
        Emoji[] all = [new("thumbsup", "👍")];
        Assert.Equal(new[] { "👍" }, Chars(EmojiSearch.Matches("thumsup", all)));
        Assert.Empty(EmojiSearch.Matches("thu", [new Emoji("tha", "x")])); // too short to guess
    }

    [Fact]
    public void Flags()
    {
        Assert.True(EmojiSearch.IsFlag("🇬🇧"));
        Assert.True(EmojiSearch.IsFlag("🏴󠁧󠁢󠁳󠁣󠁴󠁿"));
        Assert.False(EmojiSearch.IsFlag("🏳️‍🌈"));
        Assert.False(EmojiSearch.IsFlag("🏴‍☠️"));
        Assert.False(EmojiSearch.IsFlag("🏁"));
        Assert.False(EmojiSearch.IsFlag("😂"));
    }

    /// shared/data, which the Mac app uses too.
    private static string Data(string name, [CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "shared", "data", name);

    [Fact]
    public void OtherLanguages()
    {
        var all = EmojiSearch.Load(Data("emoji.json"), new[] { "de", "es", "ru" }.Select(l => Data($"languages/{l}.json")));
        List<string> Found(string q) => Chars(EmojiSearch.Matches(q, all));
        foreach (var q in new[] { "herz", "corazón", "CORAZON", "сердце" }) // no accent and any case work too
        {
            Assert.Contains("❤️", Found(q));
        }
        Assert.Contains("❤️", Found("herz").Take(3)); // not 🇧🇦 for :bosnia_herzegovina:
        Assert.Equal("🐈", Found("katze").First());
        Assert.Equal("coeur fuss", EmojiSearch.Fold("Cœur Fuß"));
        Assert.Equal("😂", Found("joy").First()); // English shortcodes still come first
        Assert.Contains("😂", Found("freudentränen"));
        var englishOnly = EmojiSearch.Load(Data("emoji.json"));
        Assert.DoesNotContain("❤️", Chars(EmojiSearch.Matches("herz", englishOnly)));
    }

    [Fact]
    public void BundledDataLoads()
    {
        var all = EmojiSearch.Load(Data("emoji.json"));
        Assert.True(all.Count > 1500);
        Assert.Equal("😂", EmojiSearch.Matches("joy", all).First().Char);
        Assert.Equal(new HashSet<string> { "🤩", "😮", "❕", "❗" }, Chars(EmojiSearch.Matches("wow", all)).ToHashSet());
        Assert.Equal("👍", EmojiSearch.Matches("thumsup", all).First().Char);
        // Every emoji that takes a skin tone stays one character with it.
        var toned = all.Where(e => e.Toned(3).Char != e.Char).ToList();
        Assert.True(toned.Count > 250);
        Assert.All(toned, e => Assert.Equal(1, EmojiSearch.Length(e.Toned(3).Char)));
    }
}
