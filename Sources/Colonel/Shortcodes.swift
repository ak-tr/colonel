import Foundation

/// Follows typed characters and knows when a `:shortcode` is being typed.
struct ShortcodeTracker {
    /// The letters after the colon, or nil when no shortcode is being typed.
    private(set) var query: String?
    /// Whether a colon typed now would start a shortcode (start of text or after whitespace).
    private var atBoundary = true

    /// Letters in any script, so :herz, :corazón and :сердце all work.
    static func isQueryCharacter(_ c: Character) -> Bool {
        c.isLetter || c.isNumber || c == "_" || c == "+" || c == "-"
    }

    /// The caret may have moved (click, arrow keys, app switch): forget everything.
    mutating func reset() {
        query = nil
        atBoundary = true
    }

    /// The popup was dismissed or used: stop until the next word.
    mutating func cancel() {
        query = nil
        atBoundary = false
    }

    mutating func type(_ c: Character) {
        if var q = query {
            if Self.isQueryCharacter(c) {
                q.append(c)
                query = q
                return
            }
            query = nil
        } else if c == ":" && atBoundary {
            query = ""
            return
        }
        atBoundary = c.isWhitespace
    }

    mutating func backspace() {
        guard let q = query, !q.isEmpty else {
            // Deleted the colon itself, or text we never saw.
            reset()
            return
        }
        query = String(q.dropLast())
    }
}

struct Emoji: Equatable {
    let alias: String
    let char: String
    /// Everyday words for the emoji, such as "wow" for 😮 (emojilib) and "herz" for ❤️ (CLDR),
    /// folded with `EmojiSearch.fold`. Only on its first alias.
    var keywords: [String] = []
    /// Its short names in other languages, such as "rotes herz" for ❤️, folded. Only on its first alias.
    var names: [String] = []
    /// For a saved Genmoji, its image file. `char` is then empty.
    var picture: URL? = nil

    /// The same emoji in a skin tone (1 light to 5 dark; 0 leaves it yellow), when it comes in skin tones.
    func toned(_ tone: Int) -> Emoji {
        Emoji(alias: alias, char: Self.toned(char, tone), keywords: keywords, names: names, picture: picture)
    }

    static func toned(_ text: String, _ tone: Int) -> String {
        guard (1...5).contains(tone), let modifier = Unicode.Scalar(0x1F3FA + tone) else { return text }
        let scalars = Array(text.unicodeScalars)
        // 🤝 between two people (🧑‍🤝‍🧑) takes its tone from them.
        let takesTone = { (s: Unicode.Scalar) in s.properties.isEmojiModifierBase && !(s == "\u{1F91D}" && scalars.count > 1) }
        let people = scalars.filter(takesTone).count
        // Families (👨‍👩‍👧) don't come in skin tones; couples (👩‍❤️‍👨) and 🧑‍🤝‍🧑 do.
        guard people == 1 || (people == 2 && scalars.contains { $0 == "\u{2764}" || $0 == "\u{1F91D}" }) else { return text }
        var out = String.UnicodeScalarView()
        for s in scalars {
            if s == "\u{FE0F}" && out.last == modifier { continue } // ☝️ becomes ☝🏽, not ☝🏽️
            out.append(s)
            if takesTone(s) { out.append(modifier) }
        }
        return String(out)
    }
}

enum EmojiSearch {
    /// Reads the bundled `[[alias, emoji, keyword…], …]` list (gemoji's aliases with emojilib's words),
    /// adding names and words from each `[[emoji, name, word…], …]` language file.
    static func load(_ url: URL, languages: [URL] = []) -> [Emoji] {
        let read = { (url: URL) in (try? JSONDecoder().decode([[String]].self, from: Data(contentsOf: url))) ?? [] }
        var more: [String: (names: [String], words: [String])] = [:]
        for row in languages.flatMap(read) where row.count >= 2 {
            more[plain(row[0]), default: ([], [])].names.append(fold(row[1]))
            more[plain(row[0])]!.words += row.dropFirst(2).map(fold)
        }
        var given = Set<String>()
        return read(url).compactMap { row in
            guard row.count >= 2 else { return nil }
            let extra = given.insert(plain(row[1])).inserted ? more[plain(row[1])] : nil
            return Emoji(alias: row[0], char: row[1], keywords: row.dropFirst(2).map(fold) + (extra?.words ?? []),
                         names: extra?.names ?? [])
        }
    }

    /// The bundled language files for the languages in System Settings › General › Language & Region.
    static var languages: [(code: String, url: URL)] {
        var seen = Set<String>()
        return Locale.preferredLanguages.compactMap { id in
            guard var code = Locale(identifier: id).language.languageCode?.identifier else { return nil }
            if code == "nb" || code == "nn" { code = "no" } // CLDR files Norwegian under "no"
            guard seen.insert(code).inserted,
                  let url = Bundle.main.url(forResource: code, withExtension: "json", subdirectory: "languages") else { return nil }
            return (code, url)
        }
    }

    /// Lowercase without accents, so :corazon finds corazón, :coeur cœur and :fuss fuß.
    static func fold(_ s: String) -> String {
        s.folding(options: [.caseInsensitive, .diacriticInsensitive], locale: nil)
            .replacingOccurrences(of: "œ", with: "oe").replacingOccurrences(of: "æ", with: "ae")
            .replacingOccurrences(of: "ß", with: "ss")
    }

    private static func plain(_ emoji: String) -> String { emoji.replacingOccurrences(of: "\u{FE0F}", with: "") }

    /// Shortcodes that are or start with the query, then (with `related`) emoji tagged with it as a
    /// word, so :herz finds ❤️ before :bosnia_herzegovina:. Then shortcodes containing it, emoji with
    /// a word starting with it and, from 4 letters, shortcodes one typo away (:thumsup). Within each
    /// group, recently used emoji come first, then those with the shortest name containing it
    /// ("katze" is 🐈, "rotes herz" ❤️). One row per emoji.
    static func matches(for query: String, in all: [Emoji], recent: [String] = [], related: Bool = true, limit: Int = 8) -> [Emoji] {
        let q = fold(query)
        guard !q.isEmpty else { return [] }
        let ranked = all.enumerated().compactMap { index, e -> (Int, Int, Int, Int, Emoji)? in
            let tier: Int
            if e.alias == q { tier = 0 }
            else if e.alias.hasPrefix(q) { tier = 1 }
            else if related && e.keywords.contains(q) { tier = 2 }
            else if e.alias.contains(q) { tier = 3 }
            else if related && e.keywords.contains(where: { $0.hasPrefix(q) }) { tier = 4 }
            else if q.count >= 4 && oneTypoAway(q, e.alias) { tier = 5 }
            else { return nil }
            let name = e.names.filter { $0.contains(q) }.map(\.count).min() ?? Int.max
            return (tier, recent.firstIndex(of: e.alias) ?? Int.max, name, index, e)
        }.sorted { ($0.0, $0.1, $0.2, $0.3) < ($1.0, $1.1, $1.2, $1.3) }

        var seen = Set<String>()
        return Array(ranked.map(\.4).filter { seen.insert($0.picture?.path ?? $0.char).inserted }.prefix(limit))
    }

    /// Whether `typed` is the start of `alias` with one letter wrong, missing, extra or swapped.
    static func oneTypoAway(_ typed: String, _ alias: String) -> Bool {
        let t = Array(typed), a = Array(alias)
        return (t.count - 1...t.count + 1).contains { n in n <= a.count && oneEdit(t, Array(a.prefix(n))) }
    }

    private static func oneEdit(_ x: [Character], _ y: [Character]) -> Bool {
        let (s, l) = x.count <= y.count ? (x, y) : (y, x)
        guard l.count - s.count <= 1, let i = s.indices.first(where: { s[$0] != l[$0] }) ?? (s.count < l.count ? s.count : nil)
        else { return false } // too far apart, or the same
        if s.count < l.count { return s[i...] == l[(i + 1)...] } // a letter missing or extra
        return s[(i + 1)...] == l[(i + 1)...] // a wrong letter
            || (i + 1 < s.count && s[i] == l[i + 1] && s[i + 1] == l[i] && s[(i + 2)...] == l[(i + 2)...]) // two swapped
    }
}
