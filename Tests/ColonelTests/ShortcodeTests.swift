import XCTest
@testable import Colonel

final class ShortcodeTests: XCTestCase {
    private func typed(_ text: String) -> String? {
        var t = ShortcodeTracker()
        for c in text { c == "⌫" ? t.backspace() : t.type(c) }
        return t.query
    }

    func testStartsAfterWhitespaceOrAtStart() {
        XCTAssertEqual(typed(":smi"), "smi")
        XCTAssertEqual(typed("see you :joy"), "joy")
        XCTAssertEqual(typed("line one\n:+1"), "+1")
    }

    func testIgnoresTimesAndURLs() {
        XCTAssertNil(typed("12:30"))
        XCTAssertNil(typed("http://example"))
        XCTAssertNil(typed("note:joy"))
    }

    func testSpaceAndPunctuationEndIt() {
        XCTAssertNil(typed(":joy "))
        XCTAssertNil(typed(":joy:"))
        XCTAssertNil(typed(":)"))
    }

    func testBackspaceEditsTheQuery() {
        XCTAssertEqual(typed(":joyx⌫"), "joy")
        XCTAssertEqual(typed(":j⌫"), "")
        XCTAssertNil(typed(":⌫"))
    }

    func testCancelWaitsForTheNextWord() {
        var t = ShortcodeTracker()
        ":joy".forEach { t.type($0) }
        t.cancel()
        "x:a".forEach { t.type($0) }
        XCTAssertNil(t.query)
        " :a".forEach { t.type($0) }
        XCTAssertEqual(t.query, "a")
    }

    func testRanking() {
        let all = [
            Emoji(alias: "joy_cat", char: "😹"),
            Emoji(alias: "overjoyed", char: "🥹"),
            Emoji(alias: "joy", char: "😂"),
            Emoji(alias: "joystick", char: "🕹️"),
            Emoji(alias: "tears_of_joy", char: "😂"),
        ]
        let chars = { (r: [Emoji]) in r.map(\.char) }
        XCTAssertEqual(chars(EmojiSearch.matches(for: "joy", in: all)), ["😂", "😹", "🕹️", "🥹"])
        XCTAssertEqual(chars(EmojiSearch.matches(for: "JOY", in: all, recent: ["joystick"])), ["😂", "🕹️", "😹", "🥹"])
        XCTAssertEqual(EmojiSearch.matches(for: "joy", in: all, limit: 2).count, 2)
        XCTAssertTrue(EmojiSearch.matches(for: "", in: all).isEmpty)
    }

    func testRelatedComeAfterShortcodes() {
        let all = [
            Emoji(alias: "open_mouth", char: "😮", keywords: ["surprise", "wow"]),
            Emoji(alias: "wowzers", char: "🤠"),
            Emoji(alias: "hushed", char: "😯", keywords: ["wowza"]),
        ]
        let chars = { (r: [Emoji]) in r.map(\.char) }
        XCTAssertEqual(chars(EmojiSearch.matches(for: "wow", in: all)), ["🤠", "😮", "😯"])
        XCTAssertEqual(chars(EmojiSearch.matches(for: "wow", in: all, related: false)), ["🤠"])
    }

    func testSkinTones() {
        XCTAssertEqual(Emoji.toned("👍", 3), "👍🏽")
        XCTAssertEqual(Emoji.toned("☝️", 1), "☝🏻")
        XCTAssertEqual(Emoji.toned("🏃‍♀️", 5), "🏃🏿‍♀️")
        XCTAssertEqual(Emoji.toned("🧑‍🤝‍🧑", 2), "🧑🏼‍🤝‍🧑🏼")
        XCTAssertEqual(Emoji.toned("🤝", 4), "🤝🏾")
        XCTAssertEqual(Emoji.toned("👨‍👩‍👧", 3), "👨‍👩‍👧")
        XCTAssertEqual(Emoji.toned("😂", 3), "😂")
        XCTAssertEqual(Emoji.toned("👍", 0), "👍")
        XCTAssertEqual(Emoji.toned("👍✅", 3), "👍🏽✅")
    }

    func testOneTypo() {
        XCTAssertTrue(EmojiSearch.oneTypoAway("thumsup", "thumbsup")) // missing
        XCTAssertTrue(EmojiSearch.oneTypoAway("thummbs", "thumbsup")) // extra
        XCTAssertTrue(EmojiSearch.oneTypoAway("thunbs", "thumbsup")) // wrong
        XCTAssertTrue(EmojiSearch.oneTypoAway("htumbs", "thumbsup")) // swapped
        XCTAssertFalse(EmojiSearch.oneTypoAway("thmbsp", "thumbsup"))
        XCTAssertFalse(EmojiSearch.oneTypoAway("tada", "rocket"))
        let all = [Emoji(alias: "thumbsup", char: "👍")]
        XCTAssertEqual(EmojiSearch.matches(for: "thumsup", in: all).map(\.char), ["👍"])
        XCTAssertTrue(EmojiSearch.matches(for: "thu", in: [Emoji(alias: "tha", char: "x")]).isEmpty) // too short to guess
    }

    func testBundledDataLoads() throws {
        let url = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("Resources/emoji.json")
        let all = EmojiSearch.load(url)
        XCTAssertGreaterThan(all.count, 1500)
        XCTAssertEqual(EmojiSearch.matches(for: "joy", in: all).first?.char, "😂")
        XCTAssertEqual(Set(EmojiSearch.matches(for: "wow", in: all).map(\.char)), ["🤩", "😮", "❕", "❗"])
        XCTAssertEqual(EmojiSearch.matches(for: "thumsup", in: all).first?.char, "👍")
        // Every emoji that takes a skin tone stays one character with it.
        let toned = all.filter { $0.toned(3).char != $0.char }
        XCTAssertGreaterThan(toned.count, 250)
        XCTAssertTrue(toned.allSatisfy { $0.toned(3).char.count == 1 })
    }
}
