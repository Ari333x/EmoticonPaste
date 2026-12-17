import AppKit
import Combine

struct Face: Identifiable {
    let name: String
    let text: String
    let folder: String
    let keywords: String
    var id: String { text }
}

struct Catalog {
    static let all = "All Emoticons", stars = "Favorites", recent = "Recent"
    let folders: [String]
    let faces: [Face]
    let byText: [String: Face]

    init() throws {
        guard let url = Bundle.main.url(forResource: "Faces", withExtension: "tsv") else {
            throw CocoaError(.fileNoSuchFile)
        }
        var groups = [String](), entries = [Face](), seen = Set<String>()
        var folder = "", tags = ""
        for line in try String(contentsOf: url, encoding: .utf8).split(whereSeparator: \.isNewline) {
            let columns = line.components(separatedBy: "\t")
            guard (2...3).contains(columns.count), !columns[0].isEmpty, !columns[1].isEmpty else {
                throw CocoaError(.fileReadCorruptFile)
            }
            if columns[0].hasPrefix("#") {
                folder = String(columns[0].dropFirst())
                tags = folder + " " + columns[1]
                groups.append(folder)
            } else {
                guard !folder.isEmpty, seen.insert(columns[1]).inserted else {
                    throw CocoaError(.fileReadCorruptFile)
                }
                let keywords = [columns[0], tags, columns.count == 3 ? columns[2] : ""].joined(separator: " ")
                entries.append(Face(name: columns[0], text: columns[1], folder: folder, keywords: keywords))
            }
        }
        // Match the first page on Windows, then alternate categories.
        let first = ["Sunshine", "Shrug", "Bear", "Heart eyes", "Table flip", "Cool shades", "Bear hug",
                     "Flower smile", "Lenny face", "Crying", "Cat", "Magic", "Disapproval", "Hello",
                     "Cheeky", "So happy", "Sleepy", "Shocked", "High five", "Blushing"]
        var ordered = first.compactMap { name in entries.first { $0.name == name } }
        let featured = Set(ordered.map(\.text))
        let remaining = Dictionary(grouping: entries.filter { !featured.contains($0.text) }, by: \.folder)
        for row in 0..<(remaining.values.map(\.count).max() ?? 0) {
            for group in groups {
                if let list = remaining[group], row < list.count { ordered.append(list[row]) }
            }
        }
        folders = groups
        faces = ordered
        byText = Dictionary(uniqueKeysWithValues: entries.map { ($0.text, $0) })
    }
}

final class Library: ObservableObject {
    let catalog: Catalog
    private let defaults: UserDefaults
    private let clipboard: NSPasteboard
    @Published private(set) var folder = Catalog.all
    @Published private(set) var results: [Face]
    @Published private(set) var favorites: Set<String>
    @Published private(set) var recent: [String]
    @Published var query = "" { didSet { if oldValue != query { filter() } } }
    @Published var selection: Int?
    @Published var message = ""
    @Published var hideAfterCopy: Bool { didSet { defaults.set(hideAfterCopy, forKey: "hideAfterCopy") } }
    @Published var shortcut = ""
    @Published var focusRequest = 0
    @Published var scrollRequest = 0
    @Published var scrollIndex = 0
    private(set) var back = [String](), forward = [String]()
    private var clearMessage: DispatchWorkItem?
    var hide: () -> Void = {}
    var settings: () -> Void = {}

    init(defaults: UserDefaults = .standard, clipboard: NSPasteboard = .general) throws {
        self.defaults = defaults
        self.clipboard = clipboard
        let catalog = try Catalog()
        self.catalog = catalog
        results = catalog.faces
        favorites = Set(defaults.stringArray(forKey: "favorites") ?? [])
        recent = defaults.stringArray(forKey: "recent") ?? []
        hideAfterCopy = defaults.object(forKey: "hideAfterCopy") as? Bool ?? true
    }

    func open(_ target: String, remember: Bool = true) {
        if remember && folder != target {
            back.append(folder)
            forward.removeAll()
        }
        folder = target
        if query.isEmpty { filter() } else { query = "" }
        focusRequest += 1
    }

    func goBack() {
        guard let target = back.popLast() else { return }
        forward.append(folder)
        open(target, remember: false)
    }

    func goForward() {
        guard let target = forward.popLast() else { return }
        back.append(folder)
        open(target, remember: false)
    }

    private func filter() {
        let term = query.trimmingCharacters(in: .whitespacesAndNewlines)
        let words = term.lowercased().split(separator: " ").map(String.init)
        var list: [Face]
        switch folder {
        case Catalog.recent: list = recent.compactMap { catalog.byText[$0] }
        case Catalog.stars: list = catalog.faces.filter { favorites.contains($0.text) }
        case Catalog.all: list = catalog.faces
        default: list = catalog.faces.filter { $0.folder == folder }
        }
        if !term.isEmpty {
            list = list.filter { face in
                let keys = face.keywords.lowercased()
                return face.text.contains(term) || words.allSatisfy { keys.contains($0) }
            }
            func rank(_ face: Face) -> Int {
                if face.name.lowercased() == term.lowercased() || face.text == term { return 0 }
                return face.name.localizedCaseInsensitiveContains(term) ? 1 : 2
            }
            list.sort { rank($0) < rank($1) }
        }
        results = list
        selection = term.isEmpty || list.isEmpty ? nil : 0
        message = ""
        scroll(to: 0)
    }

    private func scroll(to index: Int) {
        scrollIndex = index
        scrollRequest += 1
    }

    func select(_ index: Int) {
        guard !results.isEmpty else { return }
        let clamped = min(max(index, 0), results.count - 1)
        selection = clamped
        scroll(to: clamped)
    }

    func toggle(_ face: Face) {
        let added = favorites.insert(face.text).inserted
        if !added { favorites.remove(face.text) }
        defaults.set(Array(favorites), forKey: "favorites")
        if folder == Catalog.stars { filter() }
        say(added ? "Added to Favorites." : "Removed from Favorites.")
    }

    func clearRecent() {
        recent.removeAll()
        defaults.removeObject(forKey: "recent")
        if folder == Catalog.recent { filter() }
    }

    func copy(_ face: Face) {
        clipboard.clearContents()
        guard clipboard.setString(face.text, forType: .string) else {
            say("Couldn't copy. Try again.")
            return
        }
        recent.removeAll { $0 == face.text }
        recent.insert(face.text, at: 0)
        recent = Array(recent.prefix(40))
        defaults.set(recent, forKey: "recent")
        if folder == Catalog.recent { filter() }
        if hideAfterCopy { hide() } else { say("Copied! Paste with ⌘V.") }
    }

    func say(_ text: String) {
        message = text
        clearMessage?.cancel()
        let reset = DispatchWorkItem { [weak self] in self?.message = "" }
        clearMessage = reset
        DispatchQueue.main.asyncAfter(deadline: .now() + 3, execute: reset)
    }
}
