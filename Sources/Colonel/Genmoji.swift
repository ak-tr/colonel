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
    private static var window: NSWindow?

    static func show(_ state: AppState) {
        window?.close()
        let w = NSWindow(contentRect: .zero, styleMask: [.titled, .closable], backing: .buffered, defer: false)
        w.title = "Save Genmoji"
        w.isReleasedWhenClosed = false
        w.contentViewController = NSHostingController(
            rootView: SaveGenmojiView(glyph: GenmojiStore.readClipboardIfAllowed(), close: { [weak w] in w?.close() })
                .environmentObject(state)
        )
        w.center()
        window = w
        NSApp.activate(ignoringOtherApps: true)
        w.makeKeyAndOrderFront(nil)
        w.orderFrontRegardless()
    }
}

struct SaveGenmojiView: View {
    @EnvironmentObject var state: AppState
    @State var glyph: (data: Data, description: String)?
    let close: () -> Void
    @State private var name = ""
    @State private var failed = false
    @State private var notGenmoji = false

    var body: some View {
        VStack(spacing: 16) {
            if let glyph {
                Image(nsImage: NSImage(data: glyph.data) ?? NSImage())
                    .resizable()
                    .frame(width: 96, height: 96)
                    .accessibilityLabel(glyph.description)
                Text(glyph.description)
                    .font(.system(size: 13))
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                    .fixedSize(horizontal: false, vertical: true)
                HStack(spacing: 2) {
                    Text(":").foregroundStyle(.secondary)
                    TextField("Shortcode", text: $name, prompt: Text("name"))
                        .textFieldStyle(.roundedBorder)
                        .onChange(of: name) { _, new in
                            let clean = String(new.lowercased().filter(ShortcodeTracker.isQueryCharacter))
                            if clean != name { name = clean }
                            failed = false
                        }
                        .onSubmit(save)
                    Text(":").foregroundStyle(.secondary)
                }
                Text(problem ?? " ")
                    .font(.caption)
                    .foregroundStyle(.red)
                HStack {
                    Spacer()
                    Button("Cancel", action: close)
                        .keyboardShortcut(.cancelAction)
                    Button("Save", action: save)
                        .keyboardShortcut(.defaultAction)
                        .disabled(name.isEmpty || problem != nil)
                }
            } else {
                // macOS lets an app read the clipboard without asking only when you paste into it.
                Image(systemName: "doc.on.clipboard")
                    .font(.system(size: 40))
                    .foregroundStyle(.secondary)
                Text(notGenmoji ? "That isn’t a Genmoji. Copy one in Messages first." : "Paste the Genmoji you copied.")
                    .multilineTextAlignment(.center)
                    .fixedSize(horizontal: false, vertical: true)
                HStack {
                    Spacer()
                    Button("Cancel", action: close)
                        .keyboardShortcut(.cancelAction)
                    PasteButton(supportedContentTypes: [.flatRTFD], payloadAction: paste)
                }
            }
        }
        .padding(24)
        .frame(width: 340)
        .onPasteCommand(of: [.flatRTFD], perform: paste)
    }

    private func paste(_ providers: [NSItemProvider]) {
        guard let provider = providers.first else { return }
        provider.loadDataRepresentation(forTypeIdentifier: UTType.flatRTFD.identifier) { data, _ in
            let found = data.flatMap(GenmojiStore.genmoji(inRTFD:))
            DispatchQueue.main.async {
                glyph = found
                notGenmoji = found == nil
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
