import AppKit
import SwiftUI
import UniformTypeIdentifiers

/// Genmoji saved from the clipboard: one HEIC file each, named after its shortcode. The image data
/// alone rebuilds the Genmoji, its identity and description included. Genmoji need macOS 15.
enum GenmojiStore {
    static let folder = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        .appendingPathComponent("Colonel/Genmoji", isDirectory: true)

    /// Every saved Genmoji, found by its shortcode or by the words in its description.
    static func load() -> [Emoji] {
        guard #available(macOS 15, *) else { return [] }
        let files = (try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)) ?? []
        return files.filter { $0.pathExtension == "heic" }.compactMap { url in
            guard let data = try? Data(contentsOf: url) else { return nil }
            let words = NSAdaptiveImageGlyph(imageContent: data).contentDescription
                .split(whereSeparator: { !$0.isLetter && !$0.isNumber }).map { EmojiSearch.fold(String($0)) }
            return Emoji(alias: url.deletingPathExtension().lastPathComponent, char: "",
                         keywords: words.filter { $0.count >= 3 }, picture: url)
        }.sorted { $0.alias < $1.alias }
    }

    static func save(_ data: Data, as name: String) throws {
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        try data.write(to: folder.appendingPathComponent(name + ".heic"))
    }

    static func delete(_ url: URL) {
        try? FileManager.default.removeItem(at: url)
        images[url] = nil
    }

    private static var images: [URL: NSImage] = [:]

    static func image(_ url: URL) -> NSImage {
        if let image = images[url] { return image }
        let image = NSImage(contentsOf: url) ?? NSImage()
        images[url] = image
        return image
    }

    /// The first Genmoji in rich text (RTFD), as Messages copies it: its image data and description.
    /// Inside the app bundle AppKit reads it back as a plain picture attachment, so that counts too
    /// when its image rebuilds a Genmoji (one with a description).
    static func genmoji(inRTFD data: Data) -> (data: Data, description: String)? {
        guard #available(macOS 15, *),
              let text = try? NSAttributedString(data: data, options: [.documentType: NSAttributedString.DocumentType.rtfd],
                                                 documentAttributes: nil) else { return nil }
        var found: NSAdaptiveImageGlyph?
        text.enumerateAttributes(in: NSRange(location: 0, length: text.length)) { attributes, _, stop in
            if let glyph = attributes[.adaptiveImageGlyph] as? NSAdaptiveImageGlyph {
                found = glyph
            } else if let image = (attributes[.attachment] as? NSTextAttachment)?.fileWrapper?.regularFileContents {
                let glyph = NSAdaptiveImageGlyph(imageContent: image)
                if !glyph.contentDescription.isEmpty { found = glyph }
            }
            if found != nil { stop.pointee = true }
        }
        return found.map { ($0.imageContent, $0.contentDescription) }
    }

    /// The copied Genmoji, if Colonel may read the clipboard without macOS asking. Since macOS 15.4
    /// that takes Always Allow in Privacy & Security; otherwise the Genmoji has to be pasted in.
    static func readClipboardIfAllowed() -> (data: Data, description: String)? {
        if #available(macOS 15.4, *), NSPasteboard.general.accessBehavior != .alwaysAllow { return nil }
        return NSPasteboard.general.data(forType: .rtfd).flatMap(genmoji(inRTFD:))
    }

    /// Puts a saved Genmoji on the clipboard: as a Genmoji for apps that take them (Messages, Notes,
    /// Mail), and as a picture for apps that only take images.
    @available(macOS 15, *)
    static func copy(_ url: URL) -> Bool {
        guard let data = try? Data(contentsOf: url) else { return false }
        let text = NSAttributedString(adaptiveImageGlyph: NSAdaptiveImageGlyph(imageContent: data), attributes: [:])
        guard let rtfd = text.rtfd(from: NSRange(location: 0, length: text.length), documentAttributes: [:]) else { return false }
        let pasteboard = NSPasteboard.general
        pasteboard.clearContents()
        pasteboard.setData(rtfd, forType: .rtfd)
        if let tiff = image(url).tiffRepresentation, let png = NSBitmapImageRep(data: tiff)?.representation(using: .png, properties: [:]) {
            pasteboard.setData(png, forType: .png)
        }
        return true
    }
}

// MARK: - Saving

enum SaveGenmojiWindow {
    private static var popover: NSPopover?
    private static var window: NSWindow?

    /// Opens under Colonel's menu-bar icon, or in a window if the icon can't be found.
    static func show(_ state: AppState) {
        popover?.close()
        window?.close()
        let host = NSHostingController(
            rootView: SaveGenmojiView(glyph: GenmojiStore.readClipboardIfAllowed(), close: close).environmentObject(state)
        )
        NSApp.activate(ignoringOtherApps: true)
        // SwiftUI's MenuBarExtra doesn't expose its status item, but its button is the only view in the one
        // status-bar window that's on screen (AppKit keeps spare ones off screen).
        let icon = NSApp.windows.first { w in
            w.className.contains("StatusBarWindow") && NSScreen.screens.contains { $0.frame.intersects(w.frame) }
        }
        if let button = icon?.contentView {
            let p = NSPopover()
            p.behavior = .transient
            p.contentViewController = host
            p.show(relativeTo: button.bounds, of: button, preferredEdge: .minY)
            p.contentViewController?.view.window?.makeKey()
            popover = p
        } else {
            let w = NSWindow(contentViewController: host)
            w.title = "Save Genmoji"
            w.styleMask = [.titled, .closable]
            w.isReleasedWhenClosed = false
            w.center()
            w.makeKeyAndOrderFront(nil)
            window = w
        }
    }

    static func close() {
        popover?.performClose(nil)
        window?.close()
    }
}

struct SaveGenmojiView: View {
    @EnvironmentObject var state: AppState
    @State var glyph: (data: Data, description: String)?
    let close: () -> Void
    @State private var name = ""
    @State private var failed = false
    @State private var notGenmoji = false
    @FocusState private var nameFocused: Bool

    var body: some View {
        VStack(spacing: 14) {
            if let glyph {
                let image = NSImage(data: glyph.data) ?? NSImage()
                ZStack {
                    // The Genmoji's own colours, blurred, as a glow behind it.
                    Image(nsImage: image).resizable().frame(width: 88, height: 88).blur(radius: 22).opacity(0.55)
                    Image(nsImage: image).resizable().frame(width: 88, height: 88)
                        .shadow(color: .black.opacity(0.15), radius: 4, y: 2)
                }
                .frame(height: 112)
                .accessibilityLabel(glyph.description)
                Text(glyph.description)
                    .font(.callout)
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                    .lineLimit(2)
                    .fixedSize(horizontal: false, vertical: true)
                nameField
                if let problem {
                    Label {
                        Text(problem).foregroundStyle(.primary).fixedSize(horizontal: false, vertical: true)
                    } icon: {
                        Image(systemName: "exclamationmark.triangle.fill").foregroundStyle(.red)
                    }
                    .font(.callout)
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 8)
                    .padding(.horizontal, 10)
                    .background(Color.red.opacity(0.14), in: RoundedRectangle(cornerRadius: 8, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).strokeBorder(Color.red.opacity(0.45)))
                }
                Button("Save", action: save)
                    .buttonStyle(WideButtonStyle())
                    .keyboardShortcut(.defaultAction)
                    .disabled(name.isEmpty || problem != nil)
            } else {
                // macOS lets an app read the clipboard without asking only when you paste into it.
                Image(systemName: notGenmoji ? "questionmark.square.dashed" : "doc.on.clipboard")
                    .font(.system(size: 30, weight: .light))
                    .foregroundStyle(.secondary)
                    .frame(width: 72, height: 72)
                    .background(.quaternary.opacity(0.5), in: RoundedRectangle(cornerRadius: 18, style: .continuous))
                Text(notGenmoji ? "That isn’t a Genmoji. Copy one in Messages first." : "Paste the Genmoji you copied.")
                    .font(.callout)
                    .multilineTextAlignment(.center)
                    .fixedSize(horizontal: false, vertical: true)
                PasteButton(supportedContentTypes: [.flatRTFD], payloadAction: paste)
                    .controlSize(.large)
            }
        }
        .padding(20)
        .frame(width: 280)
        .onPasteCommand(of: [.flatRTFD], perform: paste)
        .onExitCommand(perform: close)
        .onAppear { nameFocused = true }
    }

    /// The shortcode as it's typed, colons included.
    private var nameField: some View {
        HStack(spacing: 1) {
            Text(":")
            // As wide as the name (or the prompt), so the closing colon sits right after it.
            Text(name.isEmpty ? "name" : name).hidden().overlay(alignment: .leading) {
                if name.isEmpty { Text("name").foregroundStyle(.tertiary) }
            }.overlay(
                TextField("Shortcode", text: $name, prompt: Text(""))
                    .textFieldStyle(.plain)
                    .foregroundStyle(.primary)
                    .frame(width: nil)
                    .padding(.trailing, -4)
                    .focused($nameFocused)
                .onChange(of: name) { _, new in
                    let clean = String(new.lowercased().filter(ShortcodeTracker.isQueryCharacter))
                    if clean != name { name = clean }
                    failed = false
                }
                .onSubmit(save)
            )
            .padding(.trailing, 2)
            Text(":")
        }
        .font(.system(size: 15, design: .monospaced))
        .foregroundStyle(.secondary)
        .padding(.horizontal, 12)
        .frame(maxWidth: .infinity, minHeight: 34)
        .background(.background.opacity(0.6), in: RoundedRectangle(cornerRadius: 8, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: 8, style: .continuous)
                .strokeBorder(problem != nil ? Color.red : nameFocused ? Color(nsColor: .controlAccentColor) : Color.secondary.opacity(0.3),
                              lineWidth: nameFocused || problem != nil ? 1.5 : 1)
        )
        .contentShape(Rectangle())
        .onTapGesture { nameFocused = true }
    }

    private func paste(_ providers: [NSItemProvider]) {
        guard let provider = providers.first else { return }
        provider.loadDataRepresentation(forTypeIdentifier: UTType.flatRTFD.identifier) { data, _ in
            let found = data.flatMap(GenmojiStore.genmoji(inRTFD:))
            DispatchQueue.main.async {
                glyph = found
                notGenmoji = found == nil
                nameFocused = true
            }
        }
    }

    private var problem: String? {
        if failed { return "Couldn’t save it." }
        guard !name.isEmpty, let owner = state.owner(of: name) else { return nil }
        return "\(owner) already uses :\(name):."
    }

    private func save() {
        guard let glyph, !name.isEmpty, problem == nil else { return }
        do {
            try GenmojiStore.save(glyph.data, as: name)
            state.reloadGenmoji()
            close()
        } catch {
            failed = true
        }
    }
}

/// A full-width accent button. The system's prominent style loses its label in a popover that isn't key.
private struct WideButtonStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View { WideButton(configuration: configuration) }

    // A ButtonStyle's own environment doesn't follow .disabled; a view inside it does.
    private struct WideButton: View {
        let configuration: Configuration
        @Environment(\.isEnabled) private var enabled

        var body: some View {
            configuration.label
            .font(.body.weight(.medium))
            .foregroundStyle(enabled ? AnyShapeStyle(Color.white) : AnyShapeStyle(.tertiary))
            .frame(maxWidth: .infinity, minHeight: 30)
            .background(enabled ? Color(nsColor: .controlAccentColor) : Color.secondary.opacity(0.1),
                        in: RoundedRectangle(cornerRadius: 8, style: .continuous))
            .opacity(configuration.isPressed ? 0.8 : 1)
            .contentShape(Rectangle())
        }
    }
}

/// An emoji, or a saved Genmoji's picture, at a given size.
struct EmojiGlyph: View {
    let emoji: Emoji
    let size: CGFloat

    var body: some View {
        if let url = emoji.picture {
            // As wide as an emoji character, so names line up in the list.
            Image(nsImage: GenmojiStore.image(url)).resizable().scaledToFit().frame(width: size * 1.25, height: size * 1.25)
        } else {
            Text(emoji.char).font(.system(size: size)).lineLimit(1)
        }
    }
}
