import SwiftUI

private extension Color {
    init(rgb: Int) {
        self.init(red: Double(rgb >> 16 & 255) / 255, green: Double(rgb >> 8 & 255) / 255,
                  blue: Double(rgb & 255) / 255)
    }
    static let navy = Color(rgb: 0x153D83)
    static let cream = Color(rgb: 0xECE9D8)
    static let line = Color(rgb: 0xD1CEBD)
}

private func gradient(_ colors: Int...) -> LinearGradient {
    LinearGradient(colors: colors.map { Color(rgb: $0) }, startPoint: .top, endPoint: .bottom)
}

private let icons = [
    Catalog.all: "📂", Catalog.stars: "⭐", Catalog.recent: "🕘", "Happy": "😊", "Love": "❤️",
    "Playful": "😜", "Sad": "😢", "Angry": "😠", "Surprised": "😮", "Confused": "🤔",
    "Sleepy": "😴", "Animals": "🐻", "Gestures": "👍", "Party": "🎉", "Classics": "💬"
]

private struct DragArea: NSViewRepresentable {
    class Handle: NSView {
        override func mouseDown(with event: NSEvent) { window?.performDrag(with: event) }
    }
    func makeNSView(context: Context) -> Handle { Handle() }
    func updateNSView(_ nsView: Handle, context: Context) {}
}

private struct FolderGroup: View {
    @ObservedObject var library: Library
    let name: String
    let folders: [String]
    @State private var expanded = true
    @State private var hovered: String?

    var body: some View {
        VStack(spacing: 0) {
            Button {
                expanded.toggle()
            } label: {
                HStack {
                    Text(name).bold()
                    Spacer()
                    Image(systemName: expanded ? "chevron.up.2" : "chevron.down.2")
                        .font(.system(size: 9, weight: .bold))
                        .frame(width: 17, height: 17).background(.white, in: Circle())
                }
                .padding(.horizontal, 9).frame(height: 27)
                .foregroundColor(.navy)
                .background(LinearGradient(colors: [.white, Color(rgb: 0xBED4FA)],
                                           startPoint: .leading, endPoint: .trailing))
            }
            if expanded {
                VStack(spacing: 0) {
                    ForEach(folders, id: \.self) { folder in
                        let active = library.folder == folder
                        Button { library.open(folder) } label: {
                            HStack(spacing: 6) {
                                Text(icons[folder] ?? "📁").font(.system(size: 15))
                                Text(folder)
                            }
                            .padding(.horizontal, 7)
                            .frame(maxWidth: .infinity, minHeight: 25, alignment: .leading)
                            .foregroundColor(active ? .white : .navy)
                            .background(active ? Color(rgb: 0x316AC5) : hovered == folder ? .white : .clear)
                            .contentShape(Rectangle())
                        }
                        .onHover { hovered = $0 ? folder : nil }
                    }
                }.padding(5)
            }
        }
        .background(Color(rgb: 0xD6E5FF))
        .clipShape(RoundedRectangle(cornerRadius: 4))
        .overlay(RoundedRectangle(cornerRadius: 4).stroke(.white, lineWidth: 1))
    }
}

private struct FaceButton: View {
    let face: Face
    let saved: Bool
    let selected: Bool
    let copy: () -> Void
    let favorite: () -> Void
    @State private var hovered = false

    var body: some View {
        Button(action: copy) {
            VStack(spacing: 0) {
                Text(verbatim: face.text)
                    .font(.system(size: 21))
                    .lineLimit(1).minimumScaleFactor(0.42)
                    .padding(.horizontal, 8).frame(maxHeight: .infinity)
                    .foregroundColor(Color(rgb: 0x121D33))
                Text(face.name).foregroundColor(Color(rgb: 0x55647B)).padding(.bottom, 9)
            }
            .frame(maxWidth: .infinity).frame(height: 82)
            .background(selected ? Color(rgb: 0xDBEAFF) : hovered ? Color(rgb: 0xEFF6FF) : .white)
            .overlay(RoundedRectangle(cornerRadius: 3)
                .stroke(Color(rgb: selected || hovered ? 0x478AE3 : 0xD5DEEB)))
            .overlay(alignment: .topTrailing) {
                if saved { Image(systemName: "star.fill").foregroundColor(.orange).padding(4) }
            }
            .contentShape(Rectangle())
        }
        .onHover { hovered = $0 }
        .accessibilityLabel("Copy " + face.name)
        .contextMenu {
            Button(saved ? "Remove from Favorites" : "Add to Favorites", action: favorite)
        }
    }
}

struct PickerView: View {
    @ObservedObject var library: Library
    @FocusState private var searching: Bool

    var body: some View {
        VStack(spacing: 0) {
            titleBar
            VStack(spacing: 0) {
                toolbar
                searchBar
                HStack(spacing: 0) {
                    sidebar
                    VStack(spacing: 0) {
                        heading
                        // Switching folders or clearing a search must start at the first row.
                        grid.id([library.folder, library.query])
                    }.background(.white)
                }
                footer
            }
            .padding([.horizontal, .bottom], 3)
        }
        .frame(width: 886, height: 648)
        .background(Color(rgb: 0x075BE7))
        .clipShape(RoundedRectangle(cornerRadius: 8))
        .buttonStyle(.plain)
        .font(.system(size: 12))
        .foregroundColor(.black)
        .environment(\.colorScheme, .light)
    }

    private var titleBar: some View {
        HStack(spacing: 6) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 21, height: 21)
            Text("Emoticon Paste").font(.system(size: 15, weight: .bold))
                .shadow(color: .navy, radius: 0, x: 1, y: 1)
            Spacer()
            Button(action: library.settings) {
                Image(systemName: "gearshape.fill").frame(width: 22, height: 21)
                    .background(gradient(0x9CBEFF, 0x1449DC))
                    .overlay(RoundedRectangle(cornerRadius: 3).stroke(.white))
            }.help("Settings")
            Button(action: library.hide) {
                Image(systemName: "xmark").font(.system(size: 13, weight: .bold))
                    .frame(width: 22, height: 21).background(gradient(0xFFAA80, 0xCF2705))
                    .overlay(RoundedRectangle(cornerRadius: 3).stroke(.white))
            }.help("Hide in menu bar")
        }
        .padding(.horizontal, 7).frame(height: 32)
        .foregroundColor(.white)
        .background(DragArea())
        .background(gradient(0x1761E6, 0x4995FF, 0x0759ED, 0x0462F5, 0x0041C8))
    }

    private var toolbar: some View {
        HStack(spacing: 14) {
            Button(action: library.goBack) {
                Label("Back", systemImage: "arrow.left.circle.fill")
            }.disabled(library.back.isEmpty)
            Button(action: library.goForward) {
                Image(systemName: "arrow.right.circle.fill")
            }.disabled(library.forward.isEmpty).help("Forward")
            Divider().padding(.vertical, 6)
            Button("⭐ Favorites") { library.open(Catalog.stars) }
            Button("🕘 Recent") { library.open(Catalog.recent) }
            Divider().padding(.vertical, 6)
            Button("🪄 Random") {
                if let index = library.results.indices.randomElement() { library.select(index) }
            }.disabled(library.results.isEmpty)
            Spacer()
            Button(action: library.settings) {
                Label(library.shortcut.isEmpty ? "Shortcut" : library.shortcut, systemImage: "keyboard")
            }.help("Change shortcut")
        }
        .padding(.horizontal, 12).frame(height: 42)
        .background(gradient(0xFFFDF8, 0xECE9D8))
    }

    private var searchBar: some View {
        HStack {
            Text("Search")
            HStack(spacing: 5) {
                Image(systemName: "magnifyingglass").foregroundColor(.navy)
                TextField("Try cat, shrug or happy", text: $library.query)
                    .textFieldStyle(.plain).focused($searching)
                    .onAppear { searching = true }
                    .onChange(of: library.focusRequest) { _ in searching = true }
                if !library.query.isEmpty {
                    Button { library.query = ""; searching = true } label: {
                        Image(systemName: "xmark.circle.fill").foregroundColor(.gray)
                    }.help("Clear search")
                }
            }.padding(.horizontal, 6).frame(height: 25).background(.white)
                .border(Color(rgb: 0x7F9DB9))
            Button { library.select(0) } label: {
                HStack(spacing: 4) {
                    Image(systemName: "arrow.right.circle.fill").font(.system(size: 17)).foregroundColor(.green)
                    Text("Go")
                }
            }.help("Select the first result")
        }.padding(.horizontal, 10).frame(height: 35)
            .background(Color.cream).overlay(alignment: .top) { Color.line.frame(height: 1) }
    }

    private var sidebar: some View {
        ScrollView {
            VStack(spacing: 13) {
                FolderGroup(library: library, name: "My Collection",
                            folders: [Catalog.all, Catalog.stars, Catalog.recent])
                FolderGroup(library: library, name: "Categories", folders: library.catalog.folders)
            }.padding(.horizontal, 12).padding(.vertical, 11)
        }.frame(width: 192).background(gradient(0x7BA2E7, 0x6573D3))
    }

    private var heading: some View {
        HStack {
            Text(icons[library.folder] ?? "📂").font(.system(size: 24))
            Text(library.folder).font(.system(size: 20, weight: .bold))
            Spacer()
            Label("Click to copy", systemImage: "doc.on.doc")
        }.foregroundColor(.navy).frame(height: 48)
            .overlay(alignment: .bottom) {
                LinearGradient(colors: [Color(rgb: 0x77A3E8), .white], startPoint: .leading, endPoint: .trailing)
                    .frame(height: 2)
            }
            .padding(.horizontal, 14)
    }

    private var grid: some View {
        let faces = library.results
        let selectedID = library.selection.flatMap { faces.indices.contains($0) ? faces[$0].id : nil }
        return ScrollViewReader { proxy in
            ScrollView {
                LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 7), count: 4), spacing: 8) {
                    // Use the face itself for both tile identity and scrolling. Row numbers
                    // repeat across categories and can leave the previous tile on screen.
                    ForEach(faces) { face in
                        FaceButton(face: face, saved: library.favorites.contains(face.text),
                                   selected: selectedID == face.id, copy: { library.copy(face) },
                                   favorite: { library.toggle(face) })
                    }
                }.padding(12)
            }
            .onChange(of: library.scrollRequest) { _ in
                let index = library.scrollIndex
                guard faces.indices.contains(index) else { return }
                proxy.scrollTo(faces[index].id, anchor: index == 0 ? .top : nil)
            }
            .overlay {
                if faces.isEmpty {
                    Text(emptyMessage).foregroundColor(.secondary)
                }
            }
        }
    }

    private var emptyMessage: String {
        if !library.query.isEmpty { return "No matches in \(library.folder)." }
        return library.folder == Catalog.stars ? "Right-click a face to save it here." : "Faces you copy will show up here."
    }

    private var footer: some View {
        HStack {
            Image(systemName: "questionmark.circle.fill").foregroundColor(.blue)
            Text(library.message.isEmpty ? "Right-click a face to add or remove a favorite." : library.message)
            Spacer()
            Divider()
            Text(library.results.count == 1 ? "1 emoticon" : "\(library.results.count) emoticons")
                .padding(.horizontal, 6)
            Divider()
            Toggle("Hide after copying", isOn: $library.hideAfterCopy).toggleStyle(.checkbox)
        }.padding(.horizontal, 9).frame(height: 26).background(Color.cream)
    }
}
