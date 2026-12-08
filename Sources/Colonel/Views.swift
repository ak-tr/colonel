import AppKit
import ServiceManagement
import SwiftUI
import UniformTypeIdentifiers

@main
struct ColonelApp: App {
    @NSApplicationDelegateAdaptor private var delegate: AppDelegate

    var body: some Scene {
        MenuBarExtra {
            MenuView().environmentObject(delegate.state)
        } label: {
            MenuBarLabel().environmentObject(delegate.state)
        }
        Settings {
            SettingsView().environmentObject(delegate.state)
        }
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    let state = AppState()

    func applicationDidFinishLaunching(_ notification: Notification) {
        if !state.ready { WelcomeWindow.show(state) }
    }
}

// MARK: - Menu bar

enum Glyph {
    static let on: NSImage = {
        let image = Bundle.main.image(forResource: "MenuBarIcon")!
        image.size = NSSize(width: 18, height: 18)
        image.isTemplate = true
        image.accessibilityDescription = "Colonel"
        return image
    }()

    static let off: NSImage = {
        let image = NSImage(size: on.size, flipped: false) { rect in
            on.draw(in: rect, from: .zero, operation: .sourceOver, fraction: 0.4)
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = "Colonel (off)"
        return image
    }()
}

struct MenuBarLabel: View {
    @EnvironmentObject var state: AppState

    var body: some View {
        Image(nsImage: state.activeInFrontApp ? Glyph.on : Glyph.off)
    }
}

struct MenuView: View {
    @EnvironmentObject var state: AppState
    @Environment(\.openSettings) private var openSettings

    var body: some View {
        if !state.ready {
            Text("Colonel can’t see typing yet")
            Button("Allow Access…") { WelcomeWindow.show(state) }
            Divider()
        }
        Toggle("Enabled", isOn: $state.enabled)
            .disabled(!state.ready)
        if let app = state.frontApp, let id = app.bundleIdentifier {
            Toggle("Disable in \(app.localizedName ?? id)", isOn: Binding(
                get: { state.skipped.contains(id) },
                set: { state.setSkipped(id, $0) }
            ))
        }
        Divider()
        Button("Settings…") {
            NSApp.activate(ignoringOtherApps: true)
            openSettings()
        }
        .keyboardShortcut(",")
        Divider()
        Button("Quit Colonel") { NSApp.terminate(nil) }
            .keyboardShortcut("q")
    }
}

// MARK: - Settings

struct SettingsView: View {
    var body: some View {
        TabView {
            GeneralTab()
                .tabItem { Label("General", systemImage: "slider.horizontal.3") }
            AppearanceTab()
                .tabItem { Label("Appearance", systemImage: "paintpalette") }
            ShortcodesTab()
                .tabItem { Label("Shortcodes", systemImage: "text.badge.plus") }
            SkippedAppsTab()
                .tabItem { Label("Skipped Apps", systemImage: "square.grid.2x2") }
            PermissionsTab()
                .tabItem { Label("Permissions", systemImage: "lock") }
        }
        .frame(width: 500)
    }
}

struct GeneralTab: View {
    @AppStorage("minLetters") private var minLetters = 2
    @AppStorage("related") private var related = true
    @AppStorage("skinTone") private var skinTone = 0
    @State private var openAtLogin = SMAppService.mainApp.status == .enabled

    var body: some View {
        Form {
            Section {
                Picker("Show suggestions after", selection: $minLetters) {
                    ForEach(1...4, id: \.self) { Text($0 == 1 ? "1 letter" : "\($0) letters").tag($0) }
                }
            } footer: {
                Text("Waiting for 2 letters keeps :P and :D from opening the popup.")
                    .font(.caption).foregroundStyle(.secondary)
            }
            Section {
                Picker("Skin tone", selection: $skinTone) {
                    ForEach(0..<6, id: \.self) { tone in
                        Text(Emoji.toned("👋", tone))
                            .accessibilityLabel(["Default", "Light", "Medium light", "Medium", "Medium dark", "Dark"][tone])
                            .tag(tone)
                    }
                }
                .pickerStyle(.segmented)
                Toggle("Include related emoji", isOn: $related)
            } footer: {
                Text(":wow also finds 😮 and 🤩, not only shortcodes with “wow” in them." + Self.languageNote)
                    .font(.caption).foregroundStyle(.secondary)
            }
            Section {
                Toggle("Open at login", isOn: $openAtLogin)
                    .onChange(of: openAtLogin) { _, on in
                        do {
                            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
                        } catch {
                            openAtLogin = SMAppService.mainApp.status == .enabled
                        }
                    }
            }
        }
        .formStyle(.grouped)
        .frame(height: 320)
    }

    /// Names the other languages searched, from the Mac's language list.
    private static let languageNote: String = {
        let names = EmojiSearch.languages.compactMap { Locale.current.localizedString(forLanguageCode: $0.code) }
        guard !names.isEmpty else {
            return " Add a language in System Settings › General › Language & Region to search in it too."
        }
        return " Also searches in \(ListFormatter.localizedString(byJoining: names)), from your Mac’s languages."
    }()
}

struct AppearanceTab: View {
    @AppStorage("style") private var style = PopupStyle.glass
    @AppStorage("size") private var size = PopupSize.medium
    @AppStorage("layout") private var layout = PopupLayout.list
    @AppStorage("highlight") private var highlight = Highlight.blue
    @StateObject private var sample = PopupModel()

    private var look: PopupLook { PopupLook(style: style, size: size, layout: layout, highlight: highlight) }
    private static let samples: [Emoji] = [("saluting_face", "🫡"), ("vulcan_salute", "🖖"), ("medal_military", "🎖️"),
                                           ("military_helmet", "🪖"), ("star", "⭐")].map { Emoji(alias: $0, char: $1) }

    var body: some View {
        Form {
            Section {
                ZStack {
                    LinearGradient(colors: [.blue, .purple, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
                    Circle().fill(.teal).frame(width: 120).offset(x: 160, y: -50)
                    PopupView(model: sample)
                }
                .frame(height: 150)
                .clipShape(RoundedRectangle(cornerRadius: 8))
                .listRowInsets(EdgeInsets())
                .accessibilityHidden(true)
            }
            Section {
                Picker("Style", selection: $style) {
                    Text("Liquid Glass").tag(PopupStyle.glass)
                    Text("Frosted").tag(PopupStyle.frosted)
                    Text("Solid").tag(PopupStyle.solid)
                }
                Picker("Size", selection: $size) {
                    Text("Small").tag(PopupSize.small)
                    Text("Medium").tag(PopupSize.medium)
                    Text("Large").tag(PopupSize.large)
                }
                Picker("Layout", selection: $layout) {
                    Text("List").tag(PopupLayout.list)
                    Text("Grid").tag(PopupLayout.grid)
                }
                LabeledContent("Highlight") {
                    HStack(spacing: 6) {
                        ForEach(Highlight.allCases, id: \.self) { h in
                            Button { highlight = h } label: {
                                Circle()
                                    .fill(h == .accent ? AnyShapeStyle(AngularGradient(colors: [.red, .yellow, .green, .blue, .purple, .red], center: .center))
                                                       : AnyShapeStyle(h.color))
                                    .frame(width: 18, height: 18)
                                    .padding(2)
                                    .overlay(Circle().strokeBorder(h == highlight ? h.color : .clear, lineWidth: 2))
                            }
                            .buttonStyle(.plain)
                            .accessibilityLabel(h == .accent ? "Accent colour" : h.rawValue.capitalized)
                            .accessibilityAddTraits(h == highlight ? .isSelected : [])
                        }
                    }
                }
            } footer: {
                if #unavailable(macOS 26) {
                    Text("Liquid Glass needs macOS 26, so this Mac shows Frosted instead.")
                        .font(.caption).foregroundStyle(.secondary)
                }
            }
            .pickerStyle(.segmented)
        }
        .formStyle(.grouped)
        .frame(height: 400)
        .task(id: look) {
            sample.query = "salu"
            sample.look = look
            sample.matches = Array(Self.samples.prefix(layout == .grid ? 5 : 3))
            sample.selection = 0
        }
    }
}

struct ShortcodesTab: View {
    @EnvironmentObject var state: AppState
    @State private var selection: String?
    @State private var name = ""
    @State private var text = ""

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(verbatim: "Make your own shortcodes for any emoji or text, like :shrug for ¯\\_(ツ)_/¯ or :lgtm for 👍✅.")
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            VStack(spacing: 0) {
                List(state.custom.keys.sorted(), id: \.self, selection: $selection) { key in
                    HStack {
                        Text(":\(key):")
                        Spacer()
                        Text(state.custom[key] ?? "").lineLimit(1)
                    }
                }
                Divider()
                HStack(spacing: 8) {
                    Button {
                        if let selection { state.custom[selection] = nil }
                        selection = nil
                    } label: {
                        Image(systemName: "minus").frame(width: 24, height: 22)
                    }
                    .buttonStyle(.borderless)
                    .accessibilityLabel("Remove selected shortcode")
                    .disabled(selection == nil)
                    TextField("Shortcode", text: $name, prompt: Text("shrug"))
                        .labelsHidden()
                        .onChange(of: name) { _, new in
                            let clean = String(new.lowercased().filter(ShortcodeTracker.isQueryCharacter))
                            if clean != name { name = clean }
                        }
                    TextField("Emoji or text", text: $text, prompt: Text(verbatim: "¯\\_(ツ)_/¯"))
                        .labelsHidden()
                    Button("Add") {
                        state.custom[name] = text
                        selection = name
                        name = ""
                        text = ""
                    }
                    .disabled(name.isEmpty || text.isEmpty)
                }
                .padding(6)
            }
            .overlay(RoundedRectangle(cornerRadius: 6).stroke(Color(nsColor: .separatorColor)))
            Text("Shortcodes use letters, numbers, _, + and -. Yours come before the built-in ones.")
                .font(.caption).foregroundStyle(.secondary)
        }
        .padding(20)
        .frame(height: 360)
    }
}

struct SkippedAppsTab: View {
    @EnvironmentObject var state: AppState
    @State private var selection: String?

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text("Colonel stays off in these apps, because they have their own :shortcode: autocomplete.")
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            VStack(spacing: 0) {
                List(state.skipped, id: \.self, selection: $selection) { AppRow(bundleID: $0) }
                Divider()
                HStack(spacing: 0) {
                    Button(action: addApps) {
                        Image(systemName: "plus").frame(width: 24, height: 22)
                    }
                    .accessibilityLabel("Add app")
                    Divider().frame(height: 14)
                    Button {
                        if let selection { state.setSkipped(selection, false) }
                        selection = nil
                    } label: {
                        Image(systemName: "minus").frame(width: 24, height: 22)
                    }
                    .accessibilityLabel("Remove selected app")
                    .disabled(selection == nil)
                    Spacer()
                }
                .buttonStyle(.borderless)
                .padding(.horizontal, 4)
                .frame(height: 28)
            }
            .overlay(RoundedRectangle(cornerRadius: 6).stroke(Color(nsColor: .separatorColor)))
            Text("You can also choose “Disable in” and the app’s name from the menu bar.")
                .font(.caption).foregroundStyle(.secondary)
        }
        .padding(20)
        .frame(height: 360)
    }

    private func addApps() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.application]
        panel.allowsMultipleSelection = true
        panel.directoryURL = URL(fileURLWithPath: "/Applications")
        guard panel.runModal() == .OK else { return }
        for url in panel.urls {
            if let id = Bundle(url: url)?.bundleIdentifier { state.setSkipped(id, true) }
        }
    }
}

struct AppRow: View {
    let bundleID: String

    var body: some View {
        let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID)
        HStack(spacing: 10) {
            Image(nsImage: url.map { NSWorkspace.shared.icon(forFile: $0.path) } ?? NSWorkspace.shared.icon(for: .application))
                .resizable()
                .frame(width: 26, height: 26)
            VStack(alignment: .leading, spacing: 1) {
                Text(url?.deletingPathExtension().lastPathComponent ?? bundleID)
                Text(bundleID).font(.caption).foregroundStyle(.secondary)
            }
        }
        .padding(.vertical, 2)
    }
}

struct PermissionsTab: View {
    @EnvironmentObject var state: AppState

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Step(number: 1, name: "Accessibility", why: "Notice a colon, find the text cursor and type the emoji for you.",
                 allowed: state.accessibilityAllowed, allow: state.requestAccessibility)
            Label("Colonel only looks at keys to spot a :shortcode:. Nothing you type is saved, and nothing leaves this Mac.",
                  systemImage: "lock")
                .font(.caption).foregroundStyle(.secondary)
        }
        .padding(20)
    }
}

// MARK: - First run

enum WelcomeWindow {
    private static var window: NSWindow?

    static func show(_ state: AppState) {
        if window == nil {
            let w = NSWindow(contentRect: .zero, styleMask: [.titled, .closable, .fullSizeContentView],
                             backing: .buffered, defer: false)
            w.titlebarAppearsTransparent = true
            w.titleVisibility = .hidden
            w.isReleasedWhenClosed = false
            w.contentViewController = NSHostingController(
                rootView: WelcomeView(close: { [weak w] in w?.close() }).environmentObject(state)
            )
            w.center()
            window = w
            // With no Dock icon, closing System Settings leaves this window buried behind other apps.
            NSWorkspace.shared.notificationCenter.addObserver(
                forName: NSWorkspace.didTerminateApplicationNotification, object: nil, queue: .main
            ) { note in
                let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
                if app?.bundleIdentifier == "com.apple.systempreferences", window?.isVisible == true { show(state) }
            }
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
        window?.orderFrontRegardless() // macOS may refuse to activate us while another app is in front
    }
}

struct WelcomeView: View {
    @EnvironmentObject var state: AppState
    let close: () -> Void

    var body: some View {
        VStack(spacing: 20) {
            VStack(spacing: 10) {
                Image(nsImage: NSApp.applicationIconImage)
                    .resizable()
                    .frame(width: 96, height: 96)
                Text("Welcome to Colonel")
                    .font(.system(size: 26, weight: .bold))
                Text("Type a colon and a few letters in any app, like :joy, and pick an emoji. Colonel needs one permission to do that.")
                    .font(.system(size: 14))
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: 420)
                    .fixedSize(horizontal: false, vertical: true)
            }
            VStack(spacing: 10) {
                Step(number: 1, name: "Accessibility",
                     why: "Notices when you type a colon, finds your text cursor so the popup appears right there, and types the emoji in for you.",
                     allowed: state.accessibilityAllowed, allow: state.requestAccessibility)
            }
            HStack(alignment: .top, spacing: 12) {
                Image(systemName: "lock")
                (Text("Your typing stays on this Mac. ").fontWeight(.semibold).foregroundColor(.primary)
                    + Text("Colonel only watches for a colon followed by letters and forgets every other key straight away. It never saves what you type, apart from a short list of emoji you picked recently, never reacts in password fields, and never connects to the internet."))
                    .font(.system(size: 12))
                    .fixedSize(horizontal: false, vertical: true)
            }
            .foregroundStyle(.secondary)
            HStack {
                Spacer()
                Button("Later", action: close)
                Button("Continue", action: close)
                    .keyboardShortcut(.defaultAction)
                    .disabled(!state.ready)
            }
        }
        .padding(.horizontal, 40)
        .padding(.top, 32)
        .padding(.bottom, 24)
        .frame(width: 560)
        .tint(.blue) // the same in every window state, even with a Graphite accent
    }
}

struct Step: View {
    let number: Int
    let name: String
    let why: String
    let allowed: Bool
    let allow: () -> Void

    var body: some View {
        HStack(spacing: 14) {
            Text("\(number)")
                .font(.system(size: 13, weight: .bold))
                .foregroundStyle(.white)
                .frame(width: 26, height: 26)
                .background(Circle().fill(allowed ? Color.green : Color.blue))
            VStack(alignment: .leading, spacing: 2) {
                Text(name).font(.system(size: 14, weight: .semibold))
                Text(why).font(.system(size: 12)).foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Spacer(minLength: 0)
            if allowed {
                Text("Allowed").foregroundStyle(.green)
            } else {
                Button("Allow…", action: allow).buttonStyle(.borderedProminent)
            }
        }
        .padding(.vertical, 14)
        .padding(.horizontal, 16)
        .background(RoundedRectangle(cornerRadius: 12).fill(Color.primary.opacity(0.05)))
        .tint(.blue)
    }
}

// MARK: - Popup

enum PopupStyle: String, CaseIterable { case glass, frosted, solid }
enum PopupSize: String, CaseIterable { case small, medium, large }
enum PopupLayout: String, CaseIterable { case list, grid }
enum Highlight: String, CaseIterable {
    case accent, blue, purple, pink, orange, green, graphite

    var color: Color {
        switch self {
        case .accent: .accentColor
        case .blue: .blue
        case .purple: .purple
        case .pink: .pink
        case .orange: .orange
        case .green: .green
        case .graphite: .gray
        }
    }
}

/// How the popup looks and how big it is, from the Appearance settings.
struct PopupLook: Equatable {
    static let columns = 5
    var style = PopupStyle.glass
    var size = PopupSize.medium
    var layout = PopupLayout.list
    var highlight = Highlight.blue

    static var current: PopupLook {
        let d = Prefs.defaults
        return PopupLook(
            style: PopupStyle(rawValue: d.string(forKey: "style") ?? "") ?? .glass,
            size: PopupSize(rawValue: d.string(forKey: "size") ?? "") ?? .medium,
            layout: PopupLayout(rawValue: d.string(forKey: "layout") ?? "") ?? .list,
            highlight: Highlight(rawValue: d.string(forKey: "highlight") ?? "") ?? .blue)
    }

    var rowHeight: CGFloat { [.small: 22, .medium: 28, .large: 36][size]! }
    var emojiSize: CGFloat { [.small: 14, .medium: 18, .large: 24][size]! }
    var fontSize: CGFloat { [.small: 11, .medium: 13, .large: 15][size]! }
    var cell: CGFloat { rowHeight * 1.6 }
    var radius: CGFloat { style == .glass ? 18 : 10 }
    var limit: Int { layout == .grid ? 10 : 8 }
    static let headerHeight: CGFloat = 20
    static let gridNameHeight: CGFloat = 22

    var width: CGFloat {
        layout == .grid ? cell * CGFloat(Self.columns) + 4 * CGFloat(Self.columns - 1) + 12
                        : [.small: 240, .medium: 280, .large: 330][size]!
    }

    func height(matches: Int, header: Bool) -> CGFloat {
        guard matches > 0 else { return 54 }
        let top = header ? Self.headerHeight : 0
        switch layout {
        case .list:
            return top + CGFloat(matches) * rowHeight + 10
        case .grid:
            let rows = CGFloat((matches + Self.columns - 1) / Self.columns)
            return top + rows * cell + (rows - 1) * 4 + Self.gridNameHeight + 12
        }
    }
}

final class PopupModel: ObservableObject {
    @Published var query = ""
    @Published var matches: [Emoji] = []
    @Published var selection = 0
    @Published var look = PopupLook.current
    var onPick: (Int) -> Void = { _ in }

    /// Every match came from emojilib's words, so none of the shortcodes contain what was typed.
    var allRelated: Bool {
        let q = EmojiSearch.fold(query)
        return !matches.contains { $0.alias.contains(q) } && matches.contains { $0.keywords.contains { $0.hasPrefix(q) } }
    }
    var height: CGFloat { look.height(matches: matches.count, header: allRelated) }
}

/// A floating panel that never takes focus from the app being typed in.
final class PopupPanel: NSPanel {
    init(model: PopupModel) {
        super.init(contentRect: .zero, styleMask: [.nonactivatingPanel, .borderless], backing: .buffered, defer: true)
        isFloatingPanel = true
        level = .popUpMenu
        hidesOnDeactivate = false
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .transient]
        backgroundColor = .clear
        isOpaque = false
        hasShadow = true
        contentView = NSHostingView(rootView: PopupView(model: model))
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
}

struct PopupView: View {
    @ObservedObject var model: PopupModel
    private var look: PopupLook { model.look }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if model.matches.isEmpty {
                VStack(alignment: .leading, spacing: 2) {
                    Text("No emoji for “\(model.query)”").font(.system(size: 13, weight: .semibold))
                    Text("Keep typing, or press esc").font(.system(size: 11)).foregroundStyle(.secondary)
                }
                .padding(.horizontal, 8)
                .padding(.vertical, 6)
            } else {
                if model.allRelated {
                    Text("Related to “\(model.query)”")
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(.secondary)
                        .padding(.horizontal, 8)
                        .frame(height: PopupLook.headerHeight, alignment: .center)
                }
                if look.layout == .grid { grid } else { list }
            }
        }
        .padding(look.layout == .grid ? 6 : 5)
        .frame(width: look.width, height: model.height, alignment: .topLeading)
        .modifier(PopupBackground(look: look))
    }

    private var list: some View {
        ForEach(Array(model.matches.enumerated()), id: \.offset) { index, emoji in
            row(emoji, selected: index == model.selection)
                .contentShape(Rectangle())
                .onTapGesture { model.onPick(index) }
        }
    }

    private var grid: some View {
        VStack(alignment: .leading, spacing: 0) {
            LazyVGrid(columns: Array(repeating: GridItem(.fixed(look.cell), spacing: 4), count: PopupLook.columns), spacing: 4) {
                ForEach(Array(model.matches.enumerated()), id: \.offset) { index, emoji in
                    let selected = index == model.selection
                    Text(emoji.char)
                        .font(.system(size: look.emojiSize * 1.5))
                        .lineLimit(1)
                        .minimumScaleFactor(0.3)
                        .frame(width: look.cell, height: look.cell)
                        .modifier(Selection(look: look, selected: selected, shape: RoundedRectangle(cornerRadius: look.cell * 0.3)))
                        .contentShape(Rectangle())
                        .onTapGesture { model.onPick(index) }
                }
            }
            if model.matches.indices.contains(model.selection) {
                let alias = model.matches[model.selection].alias
                (Text(":").foregroundColor(.secondary) + Text(alias) + Text(":").foregroundColor(.secondary))
                    .font(.system(size: 12))
                    .lineLimit(1)
                    .padding(.horizontal, 6)
                    .frame(height: PopupLook.gridNameHeight)
            }
        }
    }

    private func row(_ emoji: Emoji, selected: Bool) -> some View {
        let alias = emoji.alias
        let range = alias.range(of: model.query.lowercased())
        let before = range.map { String(alias[..<$0.lowerBound]) } ?? alias
        let hit = range.map { String(alias[$0]) } ?? ""
        let after = range.map { String(alias[$0.upperBound...]) } ?? ""
        let dim = selected ? Color.white.opacity(0.7) : Color.secondary

        return HStack(spacing: 8) {
            Text(emoji.char).font(.system(size: look.emojiSize)).lineLimit(1).fixedSize().frame(minWidth: look.emojiSize + 4)
            (Text(":").foregroundColor(dim) + Text(before) + Text(hit).bold() + Text(after) + Text(":").foregroundColor(dim))
                .font(.system(size: look.fontSize))
                .lineLimit(1)
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 8)
        .frame(height: look.rowHeight)
        .foregroundStyle(selected ? Color.white : Color.primary)
        .modifier(Selection(look: look, selected: selected, shape: RoundedRectangle(cornerRadius: look.style == .glass ? look.rowHeight / 2 : 6)))
    }
}

/// The highlight behind the selected emoji.
struct Selection<S: Shape>: ViewModifier {
    let look: PopupLook
    let selected: Bool
    let shape: S

    func body(content: Content) -> some View {
        content.background(shape.fill(selected ? look.highlight.color : .clear))
    }
}

/// Liquid Glass on macOS 26 and later (Frosted before that), Frosted, or Solid.
struct PopupBackground: ViewModifier {
    let look: PopupLook

    func body(content: Content) -> some View {
        let shape = RoundedRectangle(cornerRadius: look.radius)
        switch look.style {
        case .glass:
            if #available(macOS 26, *) {
                // Glass behind the rows, not around them, so the highlight keeps its true colour.
                content.background { Color.clear.glassEffect(.regular, in: shape) }
            } else {
                content.background(.regularMaterial, in: shape)
            }
        case .frosted:
            content.background(.regularMaterial, in: shape)
        case .solid:
            content
                .background(Color(nsColor: .windowBackgroundColor), in: shape)
                .overlay(shape.strokeBorder(Color(nsColor: .separatorColor)))
        }
    }
}
