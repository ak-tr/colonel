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

    func testBundledDataLoads() throws {
        let url = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("Resources/emoji.json")
        let all = EmojiSearch.load(url)
        XCTAssertGreaterThan(all.count, 1500)
        XCTAssertEqual(EmojiSearch.matches(for: "joy", in: all).first?.char, "😂")
        XCTAssertEqual(Set(EmojiSearch.matches(for: "wow", in: all).map(\.char)), ["🤩", "😮", "❕", "❗"])
    }
}
