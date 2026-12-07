import Foundation

/// Follows typed characters and knows when a `:shortcode` is being typed.
struct ShortcodeTracker {
    /// The letters after the colon, or nil when no shortcode is being typed.
    private(set) var query: String?
    /// Whether a colon typed now would start a shortcode (start of text or after whitespace).
    private var atBoundary = true

    static func isQueryCharacter(_ c: Character) -> Bool {
        c.isASCII && (c.isLetter || c.isNumber || c == "_" || c == "+" || c == "-")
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
    /// Everyday words for the emoji, from emojilib, such as "wow" for 😮. Only on its first alias.
    var keywords: [String] = []
}

enum EmojiSearch {
    /// Reads the bundled `[[alias, emoji, keyword…], …]` list: gemoji's aliases with emojilib's words.
    static func load(_ url: URL) -> [Emoji] {
        guard let data = try? Data(contentsOf: url),
              let rows = try? JSONDecoder().decode([[String]].self, from: data) else { return [] }
        return rows.compactMap { $0.count >= 2 ? Emoji(alias: $0[0], char: $0[1], keywords: Array($0.dropFirst(2))) : nil }
    }

    /// Shortcodes first: exact, then prefix, then substring. With `related`, then emoji tagged
    /// with the word, then with a word starting with it. Within each group, recently used emoji
    /// come first. One row per emoji.
    static func matches(for query: String, in all: [Emoji], recent: [String] = [], related: Bool = true, limit: Int = 8) -> [Emoji] {
        let q = query.lowercased()
        guard !q.isEmpty else { return [] }
        let ranked = all.enumerated().compactMap { index, e -> (Int, Int, Int, Emoji)? in
            let tier: Int
            if e.alias == q { tier = 0 }
            else if e.alias.hasPrefix(q) { tier = 1 }
            else if e.alias.contains(q) { tier = 2 }
            else if related && e.keywords.contains(q) { tier = 3 }
            else if related && e.keywords.contains(where: { $0.hasPrefix(q) }) { tier = 4 }
            else { return nil }
            return (tier, recent.firstIndex(of: e.alias) ?? Int.max, index, e)
        }.sorted { ($0.0, $0.1, $0.2) < ($1.0, $1.1, $1.2) }

        var seen = Set<String>()
        return Array(ranked.map(\.3).filter { seen.insert($0.char).inserted }.prefix(limit))
    }
}
