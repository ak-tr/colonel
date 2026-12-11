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
        XCTAssertEqual(typed(":corazón"), "corazón")
        XCTAssertEqual(typed(":сердце"), "сердце")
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

    func testGenmojiAreKeptApart() {
        // Genmoji have no text, so telling them apart by character would keep only one.
        let all = ["a", "b"].map { Emoji(alias: "cat_\($0)", char: "", picture: URL(fileURLWithPath: "/\($0).heic")) }
        XCTAssertEqual(EmojiSearch.matches(for: "cat", in: all).map(\.alias), ["cat_a", "cat_b"])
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

    /// shared/data, which the Windows app uses too.
    private let resources = URL(fileURLWithPath: #filePath)
        .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
        .appendingPathComponent("shared/data")

    func testOtherLanguages() {
        let all = EmojiSearch.load(resources.appendingPathComponent("emoji.json"),
                                   languages: ["de", "es", "ru"].map { resources.appendingPathComponent("languages/\($0).json") })
        let found = { (q: String) in EmojiSearch.matches(for: q, in: all).map(\.char) }
        for q in ["herz", "corazón", "CORAZON", "сердце"] { // no accent and any case work too
            XCTAssertTrue(found(q).contains("❤️"), "\(q): \(found(q))")
        }
        XCTAssertTrue(found("herz").prefix(3).contains("❤️"), "\(found("herz"))") // not 🇧🇦 for :bosnia_herzegovina:
        XCTAssertEqual(found("katze").first, "🐈")
        XCTAssertEqual(EmojiSearch.fold("Cœur Fuß"), "coeur fuss")
        XCTAssertEqual(found("joy").first, "😂") // English shortcodes still come first
        XCTAssertTrue(EmojiSearch.matches(for: "freudentränen", in: all).map(\.char).contains("😂"))
        let englishOnly = EmojiSearch.load(resources.appendingPathComponent("emoji.json"))
        XCTAssertFalse(EmojiSearch.matches(for: "herz", in: englishOnly).map(\.char).contains("❤️"))
    }

    func testBundledDataLoads() throws {
        let all = EmojiSearch.load(resources.appendingPathComponent("emoji.json"))
        XCTAssertGreaterThan(all.count, 1500)
        XCTAssertEqual(EmojiSearch.matches(for: "joy", in: all).first?.char, "😂")
        XCTAssertEqual(Set(EmojiSearch.matches(for: "wow", in: all).map(\.char)), ["🤩", "😮", "❕", "❗"])
        XCTAssertEqual(EmojiSearch.matches(for: "thumsup", in: all).first?.char, "👍")
        // Every emoji that takes a skin tone stays one character with it.
        let toned = all.filter { $0.toned(3).char != $0.char }
        XCTAssertGreaterThan(toned.count, 250)
        XCTAssertTrue(toned.allSatisfy { $0.toned(3).char.count == 1 })
    }

    /// Only a picture that rebuilds a Genmoji counts; plain text and ordinary pictures don't.
    func testClipboardRTFDWithoutGenmoji() throws {
        let plain = NSAttributedString(string: "hi")
        XCTAssertNil(GenmojiStore.genmoji(inRTFD: plain.rtfd(from: NSRange(location: 0, length: 2), documentAttributes: [:])!))
        let png = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: 8, pixelsHigh: 8, bitsPerSample: 8, samplesPerPixel: 4,
                                   hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
            .representation(using: .png, properties: [:])!
        let file = FileWrapper(regularFileWithContents: png)
        file.preferredFilename = "dot.png"
        let picture = NSAttributedString(attachment: NSTextAttachment(fileWrapper: file))
        XCTAssertNil(GenmojiStore.genmoji(inRTFD: picture.rtfd(from: NSRange(location: 0, length: 1), documentAttributes: [:])!))
    }
}
