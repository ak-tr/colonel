import AppKit
import ApplicationServices
import Carbon.HIToolbox
import Combine

/// Settings kept in UserDefaults. The views use the same keys through @AppStorage.
enum Prefs {
    static let defaults: UserDefaults = {
        UserDefaults.standard.register(defaults: [
            "enabled": true,
            "minLetters": 2,
            "skipped": ["com.tinyspeck.slackmacgap", "com.hnc.Discord", "com.github.GitHubClient"],
            "related": true,
            "skinTone": 0,
            "style": "glass", "size": "medium", "layout": "list", "highlight": "blue",
            // ⌃; types the last emoji again. The key is the colon key on a US layout.
            "repeatKey": kVK_ANSI_Semicolon, "repeatMods": Int(CGEventFlags.maskControl.rawValue), "repeatLabel": "⌃;",
        ])
        return UserDefaults.standard
    }()

    static var minLetters: Int { defaults.integer(forKey: "minLetters") }
    static var related: Bool { defaults.bool(forKey: "related") }
    static var skinTone: Int { defaults.integer(forKey: "skinTone") }

    /// The modifiers a shortcut can use.
    static let shortcutFlags: CGEventFlags = [.maskCommand, .maskControl, .maskAlternate, .maskShift]
    /// While Settings records a new shortcut, Colonel leaves keys alone.
    static var recordingShortcut = false

    static var recent: [String] { defaults.stringArray(forKey: "recent") ?? [] }
    static func noteUsed(_ alias: String) {
        defaults.set(Array(([alias] + recent.filter { $0 != alias }).prefix(30)), forKey: "recent")
    }
}

/// The app's state, the keyboard watcher and the popup.
final class AppState: ObservableObject {
    @Published var enabled = Prefs.defaults.bool(forKey: "enabled") {
        didSet { Prefs.defaults.set(enabled, forKey: "enabled"); if !enabled { dismiss() } }
    }
    @Published var skipped = Prefs.defaults.stringArray(forKey: "skipped") ?? [] {
        didSet { Prefs.defaults.set(skipped, forKey: "skipped") }
    }
    /// The user's own shortcodes, such as "shrug" for ¯\_(ツ)_/¯.
    @Published var custom = Prefs.defaults.dictionary(forKey: "custom") as? [String: String] ?? [:] {
        didSet { Prefs.defaults.set(custom, forKey: "custom") }
    }
    /// Genmoji saved from Messages, from the menu's Save Genmoji item.
    @Published private(set) var genmoji = GenmojiStore.load()
    /// Whether the clipboard looks like a copied Genmoji, for the menu's Save Genmoji item.
    @Published private(set) var genmojiOnClipboard = false
    private var clipboardCount = -1
    /// The last app the user was typing in (never Colonel itself).
    @Published private(set) var frontApp: NSRunningApplication?
    @Published private(set) var accessibilityAllowed = false
    @Published private(set) var ready = false

    let popup = PopupModel()
    private lazy var panel = PopupPanel(model: popup)
    private var tracker = ShortcodeTracker()
    private let emoji = Bundle.main.url(forResource: "emoji", withExtension: "json")
        .map { EmojiSearch.load($0, languages: EmojiSearch.languages.map(\.url)) } ?? []
    private var tap: CFMachPort?
    private var anchor: (point: NSPoint, lineHeight: CGFloat)?
    private var timer: Timer?
    private var observer: NSObjectProtocol?

    /// Marks the key events Colonel sends itself, so the tap lets them through.
    private static let ownEventMarker: Int64 = 0x434F4C4F4E454C

    init() {
        popup.onPick = { [weak self] in self?.insert(at: $0) }
        frontApp = NSWorkspace.shared.frontmostApplication.flatMap { $0 == .current ? nil : $0 }
        observer = NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
        ) { [weak self] note in
            guard let self else { return }
            self.dismiss()
            if let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication, app != .current {
                self.frontApp = app
            }
            // Accessibility is turned off in System Settings, so switching back from it is when to notice.
            self.refreshPermissions()
        }
        refreshPermissions()
        checkClipboard()
        AXUIElementSetMessagingTimeout(AXUIElementCreateSystemWide(), 0.25)
    }

    var activeInFrontApp: Bool {
        ready && enabled && !skipped.contains(frontApp?.bundleIdentifier ?? "")
    }

    func reloadGenmoji() { genmoji = GenmojiStore.load() }

    /// Looks only at the clipboard's types, which macOS doesn't count as reading it. A Genmoji copied
    /// on its own is rich text with no plain text or image (Colonel's own pastes add an image).
    /// Runs on every click, which includes the one that opens Colonel's menu, so the menu is never stale.
    private func checkClipboard() {
        let pasteboard = NSPasteboard.general
        guard pasteboard.changeCount != clipboardCount else { return }
        clipboardCount = pasteboard.changeCount
        let types = Set(pasteboard.types ?? [])
        let found = types.contains(.rtfd) && types.isDisjoint(with: [.string, .png, .tiff])
        if found != genmojiOnClipboard { genmojiOnClipboard = found }
    }

    /// What already uses a shortcode, if anything: an emoji, your own text, or a Genmoji.
    func owner(of name: String) -> String? {
        if let e = emoji.first(where: { $0.alias == name }) { return e.char }
        if let text = custom[name] { return text }
        if genmoji.contains(where: { $0.alias == name }) { return "Another Genmoji" }
        return nil
    }

    func setSkipped(_ bundleID: String, _ skip: Bool) {
        skipped.removeAll { $0 == bundleID }
        if skip { skipped.append(bundleID) }
    }

    // MARK: Permissions

    func refreshPermissions() {
        let ax = AXIsProcessTrusted()
        if ax != accessibilityAllowed { accessibilityAllowed = ax }
        // Colonel's tap can change events, so Accessibility is all it needs (a listen-only tap would need Input Monitoring).
        if ax && tap == nil { installTap() }
        if let tap, !ax {
            CGEvent.tapEnable(tap: tap, enable: false)
            self.tap = nil
        }
        let isReady = tap != nil
        if isReady != ready { ready = isReady }
        // macOS doesn't say when Accessibility is granted, so check every second until it is.
        if isReady {
            timer?.invalidate()
            timer = nil
        } else if timer == nil {
            timer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in self?.refreshPermissions() }
        }
    }

    /// Shows macOS's own prompt, whose Open System Settings button takes the user to the switch.
    func requestAccessibility() {
        resetAccessibility()
        _ = AXIsProcessTrustedWithOptions([kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true] as CFDictionary)
    }

    /// A switch left over from an earlier build of Colonel still names that build's code, so turning it on
    /// never applies to this one. Clearing it makes macOS add a fresh switch for the copy that's running.
    private func resetAccessibility() {
        guard let id = Bundle.main.bundleIdentifier else { return }
        let reset = Process()
        reset.executableURL = URL(fileURLWithPath: "/usr/bin/tccutil")
        reset.arguments = ["reset", "Accessibility", id]
        try? reset.run()
        reset.waitUntilExit()
    }

    // MARK: Event tap

    private func installTap() {
        let types: [CGEventType] = [.keyDown, .leftMouseDown, .rightMouseDown, .otherMouseDown]
        let mask = types.reduce(CGEventMask(0)) { $0 | (1 << $1.rawValue) }
        let callback: CGEventTapCallBack = { _, type, event, info in
            Unmanaged<AppState>.fromOpaque(info!).takeUnretainedValue().handle(type, event)
        }
        guard let tap = CGEvent.tapCreate(
            tap: .cgSessionEventTap, place: .headInsertEventTap, options: .defaultTap,
            eventsOfInterest: mask, callback: callback, userInfo: Unmanaged.passUnretained(self).toOpaque()
        ) else { return }
        CFRunLoopAddSource(CFRunLoopGetMain(), CFMachPortCreateRunLoopSource(nil, tap, 0), .commonModes)
        CGEvent.tapEnable(tap: tap, enable: true)
        self.tap = tap
    }

    /// Runs on the main thread for every key press and click. Returning nil swallows the event.
    private func handle(_ type: CGEventType, _ event: CGEvent) -> Unmanaged<CGEvent>? {
        let pass = Unmanaged.passUnretained(event)
        switch type {
        case .tapDisabledByTimeout, .tapDisabledByUserInput:
            if let tap { CGEvent.tapEnable(tap: tap, enable: true) }
            return pass
        case .keyDown:
            break
        default: // a click
            checkClipboard()
            if !(panel.isVisible && panel.frame.contains(NSEvent.mouseLocation)) { dismiss() }
            return pass
        }

        if event.getIntegerValueField(.eventSourceUserData) == Self.ownEventMarker || Prefs.recordingShortcut { return pass }
        guard activeInFrontApp, !IsSecureEventInputEnabled() else { dismiss(); return pass }

        let key = Int(event.getIntegerValueField(.keyboardEventKeycode))
        if key == Prefs.defaults.integer(forKey: "repeatKey"),
           event.flags.intersection(Prefs.shortcutFlags).rawValue == UInt64(Prefs.defaults.integer(forKey: "repeatMods")) {
            dismiss()
            repeatLast()
            return nil
        }
        if !event.flags.isDisjoint(with: [.maskCommand, .maskControl, .maskAlternate]) {
            dismiss()
            return pass
        }

        // While the popup shows matches, it owns these keys.
        if panel.isVisible {
            let count = popup.matches.count
            let grid = popup.look.layout == .grid
            // A list wraps around; a grid stops at its edges.
            let move = { (by: Int) in
                self.popup.selection = grid ? min(max(self.popup.selection + by, 0), count - 1)
                                            : (self.popup.selection + by + count) % count
            }
            switch key {
            case kVK_UpArrow where count > 0:
                move(grid ? -PopupLook.columns : -1)
                return nil
            case kVK_DownArrow where count > 0:
                move(grid ? PopupLook.columns : 1)
                return nil
            case kVK_LeftArrow where count > 0 && grid:
                move(-1)
                return nil
            case kVK_RightArrow where count > 0 && grid:
                move(1)
                return nil
            case kVK_Return where count > 0, kVK_ANSI_KeypadEnter where count > 0,
                 kVK_Tab where count > 0:
                insert(at: popup.selection)
                return nil
            case kVK_Escape:
                tracker.cancel()
                hidePopup()
                return nil
            default:
                break
            }
        }

        let wasTracking = tracker.query != nil
        switch key {
        case kVK_Delete:
            tracker.backspace()
        case kVK_Return, kVK_ANSI_KeypadEnter, kVK_Tab:
            tracker.type("\n")
        case kVK_LeftArrow, kVK_RightArrow, kVK_UpArrow, kVK_DownArrow, kVK_Home, kVK_End,
             kVK_PageUp, kVK_PageDown, kVK_ForwardDelete, kVK_Escape:
            tracker.reset()
        default:
            (NSEvent(cgEvent: event)?.characters ?? "").forEach { tracker.type($0) }
        }
        if !wasTracking && tracker.query != nil {
            // A shortcode just started: make sure this isn't a password field. AX can be slow, so not in the tap.
            DispatchQueue.main.async { [weak self] in
                guard let self, Self.focusedFieldIsSecure() else { return }
                self.tracker.cancel()
                self.hidePopup()
            }
        }
        update()
        return pass
    }

    // MARK: Popup

    private func update() {
        guard let q = tracker.query, q.count >= Prefs.minLetters else { hidePopup(); return }
        if popup.query != q { popup.selection = 0 }
        popup.query = q
        popup.look = .current
        popup.matches = EmojiSearch.matches(for: q, in: everything, recent: Prefs.recent,
                                            related: Prefs.related, limit: popup.look.limit)
            .map { $0.toned(Prefs.skinTone) }
        // Let the app draw the typed letter first, then place the popup.
        DispatchQueue.main.async { [weak self] in self?.showPopup() }
    }

    /// The user's own shortcodes, then saved Genmoji, then the built-in emoji. Yours go first, so they win ties.
    private var everything: [Emoji] {
        custom.sorted { $0.key < $1.key }.map { Emoji(alias: $0.key, char: $0.value) } + genmoji + emoji
    }

    private func showPopup() {
        guard tracker.query != nil else { return }
        if !panel.isVisible || anchor == nil { anchor = Self.caretAnchor() }
        guard let anchor, let screen = NSScreen.screens.first(where: { $0.frame.contains(anchor.point) }) ?? NSScreen.main else { return }
        let size = NSSize(width: popup.look.width, height: popup.height)
        let visible = screen.visibleFrame
        let x = min(max(anchor.point.x - 24, visible.minX + 4), visible.maxX - size.width - 4)
        var y = anchor.point.y - 6 - size.height
        if y < visible.minY { y = anchor.point.y + anchor.lineHeight + 6 } // no room below: go above the line
        panel.setFrame(NSRect(origin: NSPoint(x: x, y: y), size: size), display: true)
        panel.orderFrontRegardless()
    }

    private func hidePopup() {
        panel.orderOut(nil)
        anchor = nil
    }

    func dismiss() {
        tracker.reset()
        hidePopup()
    }

    // MARK: Inserting

    private func insert(at index: Int) {
        guard popup.matches.indices.contains(index), let q = tracker.query else { return }
        let emoji = popup.matches[index]
        tracker.reset() // emoji can follow emoji: ":joy::joy:"
        hidePopup()
        Prefs.noteUsed(emoji.alias)
        put(emoji, over: ":" + q)
    }

    /// Types the last emoji used again, for the repeat shortcut.
    private func repeatLast() {
        guard let alias = Prefs.recent.first, let emoji = everything.first(where: { $0.alias == alias }) else { return }
        put(emoji.toned(Prefs.skinTone))
    }

    /// Puts an emoji in at the caret, over `typed` if it's given.
    private func put(_ emoji: Emoji, over typed: String? = nil) {
        // After the tap returns, so the swallowed key is fully gone first.
        DispatchQueue.main.async {
            // Typing over the selected ":query" swaps it in one step. Apps that won't select it get deletes.
            if let typed, !Self.selectBeforeCaret(typed) {
                for _ in 0..<typed.count { Self.post(key: CGKeyCode(kVK_Delete)) }
            }
            if let picture = emoji.picture {
                // A Genmoji isn't text, so it goes in by pasting. That replaces what was on the clipboard.
                if #available(macOS 15, *), GenmojiStore.copy(picture) {
                    Self.post(key: CGKeyCode(kVK_ANSI_V), flags: .maskCommand)
                }
                return
            }
            // Apps drop the end of a key event's text past about 20 characters, so longer text goes in pieces.
            var piece = ""
            for c in emoji.char {
                if piece.utf16.count + c.utf16.count > 20 { Self.post(key: 0, text: piece); piece = "" }
                piece.append(c)
            }
            Self.post(key: 0, text: piece)
        }
    }

    private static func post(key: CGKeyCode, text: String? = nil, flags: CGEventFlags = []) {
        let source = CGEventSource(stateID: .privateState)
        for down in [true, false] {
            guard let e = CGEvent(keyboardEventSource: source, virtualKey: key, keyDown: down) else { continue }
            e.flags = flags
            if let text {
                let units = Array(text.utf16)
                e.keyboardSetUnicodeString(stringLength: units.count, unicodeString: units)
            }
            e.setIntegerValueField(.eventSourceUserData, value: ownEventMarker)
            e.post(tap: .cghidEventTap)
        }
    }

    // MARK: Accessibility lookups

    private static func focusedElement() -> AXUIElement? {
        var value: AnyObject?
        guard AXUIElementCopyAttributeValue(AXUIElementCreateSystemWide(), kAXFocusedUIElementAttribute as CFString, &value) == .success,
              let value, CFGetTypeID(value) == AXUIElementGetTypeID() else { return nil }
        return (value as! AXUIElement)
    }

    private static func selectedRange(of element: AXUIElement) -> CFRange? {
        var value: AnyObject?
        var range = CFRange()
        guard AXUIElementCopyAttributeValue(element, kAXSelectedTextRangeAttribute as CFString, &value) == .success,
              let value, CFGetTypeID(value) == AXValueGetTypeID(),
              AXValueGetValue(value as! AXValue, .cfRange, &range) else { return nil }
        return range
    }

    @discardableResult
    private static func select(_ range: CFRange, in element: AXUIElement) -> Bool {
        var range = range
        guard let value = AXValueCreate(.cfRange, &range) else { return false }
        return AXUIElementSetAttributeValue(element, kAXSelectedTextRangeAttribute as CFString, value) == .success
    }

    /// Selects `text` if it's just before the caret. Puts the caret back and returns false if the app won't.
    private static func selectBeforeCaret(_ text: String) -> Bool {
        let length = text.utf16.count // AX ranges count UTF-16 units
        guard let element = focusedElement(), let caret = selectedRange(of: element),
              caret.length == 0, caret.location >= length,
              select(CFRange(location: caret.location - length, length: length), in: element) else { return false }
        var selected: AnyObject?
        AXUIElementCopyAttributeValue(element, kAXSelectedTextAttribute as CFString, &selected)
        if selected as? String == text { return true }
        select(caret, in: element)
        return false
    }

    private static func focusedFieldIsSecure() -> Bool {
        guard let element = focusedElement() else { return false }
        var subrole: AnyObject?
        AXUIElementCopyAttributeValue(element, kAXSubroleAttribute as CFString, &subrole)
        return subrole as? String == kAXSecureTextFieldSubrole
    }

    /// The bottom-right of the character before the caret, in screen coordinates.
    /// Many Electron apps and web pages don't say where the caret is; then the mouse pointer stands in.
    private static func caretAnchor() -> (point: NSPoint, lineHeight: CGFloat) {
        let mouse = NSEvent.mouseLocation
        let fallback = (NSPoint(x: mouse.x, y: mouse.y - 8), CGFloat(16))
        guard let element = focusedElement(), let range = selectedRange(of: element) else { return fallback }

        // Zero-length ranges often come back empty, so ask for the character before the caret.
        var probe = CFRange(location: max(range.location - 1, 0), length: range.location > 0 ? 1 : 0)
        var boundsValue: AnyObject?
        var rect = CGRect.zero
        guard let probeValue = AXValueCreate(.cfRange, &probe),
              AXUIElementCopyParameterizedAttributeValue(element, kAXBoundsForRangeParameterizedAttribute as CFString, probeValue, &boundsValue) == .success,
              let boundsValue, CFGetTypeID(boundsValue) == AXValueGetTypeID(),
              AXValueGetValue(boundsValue as! AXValue, .cgRect, &rect),
              rect.height > 0 else { return fallback }

        // AX measures from the top-left of the main screen; AppKit from the bottom-left.
        let mainHeight = NSScreen.screens.first?.frame.height ?? 0
        return (NSPoint(x: rect.maxX, y: mainHeight - rect.maxY), rect.height)
    }
}
