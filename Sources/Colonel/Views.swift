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
            Toggle("Off in \(app.localizedName ?? id)", isOn: Binding(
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
        .frame(height: 200)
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
            Text("You can also choose “Off in this app” from the menu bar.")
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
            Step(number: 1, name: "Accessibility", why: "Find the text cursor and type the emoji for you.",
                 allowed: state.accessibilityAllowed, allow: state.requestAccessibility)
            Step(number: 2, name: "Input Monitoring", why: "Notice when you type a colon.",
                 allowed: state.inputMonitoringAllowed, allow: state.requestInputMonitoring)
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
                Text("Type a colon and a few letters in any app, like :joy, and pick an emoji. Colonel needs two permissions to do that.")
                    .font(.system(size: 14))
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: 420)
                    .fixedSize(horizontal: false, vertical: true)
            }
            VStack(spacing: 10) {
                Step(number: 1, name: "Accessibility",
                     why: "Finds your text cursor so the popup appears right there, and types the emoji in for you.",
                     allowed: state.accessibilityAllowed, allow: state.requestAccessibility)
                Step(number: 2, name: "Input Monitoring",
                     why: "Notices when you type a colon, so the popup knows when to open.",
                     allowed: state.inputMonitoringAllowed, allow: state.requestInputMonitoring)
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

final class PopupModel: ObservableObject {
    static let width: CGFloat = 280
    static let rowHeight: CGFloat = 28

    @Published var query = ""
    @Published var matches: [Emoji] = []
    @Published var selection = 0
    var onPick: (Int) -> Void = { _ in }

    var height: CGFloat { matches.isEmpty ? 54 : CGFloat(matches.count) * Self.rowHeight + 10 }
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
                ForEach(Array(model.matches.enumerated()), id: \.offset) { index, emoji in
                    row(emoji, selected: index == model.selection)
                        .contentShape(Rectangle())
                        .onTapGesture { model.onPick(index) }
                }
            }
        }
        .padding(5)
        .frame(width: PopupModel.width, height: model.height, alignment: .topLeading)
        .background(.regularMaterial, in: .rect(cornerRadius: 10))
    }

    private func row(_ emoji: Emoji, selected: Bool) -> some View {
        let alias = emoji.alias
        let range = alias.range(of: model.query.lowercased())
        let before = range.map { String(alias[..<$0.lowerBound]) } ?? alias
        let hit = range.map { String(alias[$0]) } ?? ""
        let after = range.map { String(alias[$0.upperBound...]) } ?? ""
        let dim = selected ? Color.white.opacity(0.7) : Color.secondary

        return HStack(spacing: 8) {
            Text(emoji.char).font(.system(size: 18)).frame(width: 22)
            (Text(":").foregroundColor(dim) + Text(before) + Text(hit).bold() + Text(after) + Text(":").foregroundColor(dim))
                .font(.system(size: 13))
                .lineLimit(1)
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 8)
        .frame(height: PopupModel.rowHeight)
        .foregroundStyle(selected ? Color.white : Color.primary)
        .background(RoundedRectangle(cornerRadius: 6).fill(selected ? Color.accentColor : Color.clear))
    }
}
