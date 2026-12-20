import AppKit
import Carbon
import ServiceManagement
import SwiftUI

final class HotKey {
    // Carbon uses physical keys. Registering a single shortcut needs no input monitoring.
    static let codes: [UInt32] = [0, 11, 8, 2, 14, 3, 5, 4, 34, 38, 40, 37, 46,
                                  45, 31, 35, 12, 15, 1, 17, 32, 9, 13, 7, 16, 6]
    static let letters = Array("ABCDEFGHIJKLMNOPQRSTUVWXYZ").map(String.init)
    private var key: EventHotKeyRef?
    private var handler: EventHandlerRef?
    private(set) var letter = ""
    var pressed: () -> Void = {}

    init() {
        var event = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(), { _, _, data in
            guard let data else { return OSStatus(eventNotHandledErr) }
            Unmanaged<HotKey>.fromOpaque(data).takeUnretainedValue().pressed()
            return noErr
        }, 1, &event, Unmanaged.passUnretained(self).toOpaque(), &handler)
    }

    func register(_ letter: String) -> Bool {
        if letter == self.letter && key != nil { return true }
        guard handler != nil, let index = Self.letters.firstIndex(of: letter) else { return false }
        let id = EventHotKeyID(signature: 0x45504D43, id: UInt32(index + 1))
        var next: EventHotKeyRef?
        guard RegisterEventHotKey(Self.codes[index], UInt32(cmdKey | optionKey), id,
                                  GetApplicationEventTarget(), 0, &next) == noErr else { return false }
        if let key { UnregisterEventHotKey(key) }
        key = next
        self.letter = letter
        return true
    }

    deinit {
        if let key { UnregisterEventHotKey(key) }
        if let handler { RemoveEventHandler(handler) }
    }
}

private final class PickerWindow: NSWindow {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { true }
}

@main
final class App: NSObject, NSApplicationDelegate {
    private var item: NSStatusItem!
    private var window: PickerWindow!
    private var library: Library!
    private let hotKey = HotKey()
    private var previous: NSRunningApplication?
    private var keyMonitor: Any?
    private let testing = CommandLine.arguments.contains("--smoke-test")

    static func main() {
        let app = NSApplication.shared
        let delegate = App()
        app.delegate = delegate
        app.setActivationPolicy(.accessory)
        withExtendedLifetime(delegate) { app.run() }
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        let event = NSAppleEventManager.shared().currentAppleEvent
        let login = event?.paramDescriptor(forKeyword: AEKeyword(keyAEPropData))?.enumCodeValue
            == OSType(keyAELaunchedAsLogInItem)
        do {
            if testing {
                library = try Library(defaults: UserDefaults(suiteName: UUID().uuidString)!,
                                      clipboard: NSPasteboard.withUniqueName())
            } else {
                library = try Library()
            }
        } catch {
            if testing { fatalError("Could not load Faces.tsv: \(error)") }
            NSAlert(error: error).runModal()
            NSApp.terminate(nil)
            return
        }

        window = PickerWindow(contentRect: NSRect(x: 0, y: 0, width: 886, height: 648),
                              styleMask: [.borderless], backing: .buffered, defer: false)
        window.title = "Emoticon Paste"
        window.backgroundColor = .clear
        window.isOpaque = false
        window.hasShadow = true
        window.isReleasedWhenClosed = false
        window.level = .floating
        window.collectionBehavior = [.moveToActiveSpace, .fullScreenAuxiliary]
        library.hide = { [weak self] in self?.hide() }
        library.settings = { [weak self] in self?.settings() }
        window.contentView = NSHostingView(rootView: PickerView(library: library))
        window.center()
        setupMenus()

        hotKey.pressed = { [weak self] in self?.toggle() }
        let desired = UserDefaults.standard.string(forKey: "letter") ?? "E"
        for letter in [desired, "M", "J", "K", "U"] where hotKey.register(letter) {
            library.shortcut = "⌥⌘" + letter
            break
        }
        if hotKey.letter != desired {
            library.say(library.shortcut.isEmpty ? "Shortcut busy. Pick a new one in Settings." :
                        "Shortcut busy. Using \(library.shortcut) instead.")
        }
        keyMonitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
            guard let self, self.window.isKeyWindow else { return event }
            return self.handle(event) ? nil : event
        }
        if testing {
            DispatchQueue.global().asyncAfter(deadline: .now() + 60) {
                fputs("Mac smoke test timed out\n", stderr)
                exit(1)
            }
            show()
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.8) {
                Task { @MainActor in
                    self.savePreview("mac-preview")
                    await self.testCategorySwitches()
                    DispatchQueue.main.async { self.smokeTest() }
                }
            }
        } else if !login && !CommandLine.arguments.contains("--minimized") {
            show()
        }
    }

    private func setupMenus() {
        let menu = NSMenu()
        let app = NSMenu()
        app.addItem(withTitle: "Settings…", action: #selector(settings), keyEquivalent: ",").target = self
        app.addItem(withTitle: "Hide Emoticon Paste", action: #selector(hide), keyEquivalent: "w").target = self
        app.addItem(.separator())
        app.addItem(withTitle: "Quit Emoticon Paste", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        let appItem = NSMenuItem()
        menu.addItem(appItem)
        appItem.submenu = app
        let edit = NSMenu(title: "Edit")
        edit.addItem(withTitle: "Cut", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        edit.addItem(withTitle: "Copy", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        edit.addItem(withTitle: "Paste", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        edit.addItem(withTitle: "Select All", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        let editItem = NSMenuItem()
        menu.addItem(editItem)
        editItem.submenu = edit
        NSApp.mainMenu = menu

        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        item.button?.image = NSImage(systemSymbolName: "face.smiling", accessibilityDescription: "Emoticon Paste")
        item.button?.target = self
        item.button?.action = #selector(statusClick)
        item.button?.sendAction(on: [.leftMouseUp, .rightMouseUp])
        item.button?.toolTip = "Emoticon Paste"
    }

    @objc private func statusClick() {
        guard let button = item.button else { return }
        if NSApp.currentEvent?.type == .rightMouseUp || NSApp.currentEvent?.modifierFlags.contains(.control) == true {
            let menu = NSMenu()
            menu.addItem(withTitle: "Open Emoticon Paste", action: #selector(show), keyEquivalent: "").target = self
            menu.addItem(withTitle: "Settings…", action: #selector(settings), keyEquivalent: "").target = self
            menu.addItem(withTitle: "Clear Recent", action: #selector(clearRecent), keyEquivalent: "").target = self
            menu.addItem(.separator())
            menu.addItem(withTitle: "Quit", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
            menu.popUp(positioning: nil, at: NSPoint(x: 0, y: button.bounds.minY), in: button)
        } else {
            toggle()
        }
    }

    @objc private func clearRecent() { library.clearRecent() }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if window != nil { show() }
        return true
    }

    private func toggle() {
        guard NSApp.modalWindow == nil else { return }
        if window.isKeyWindow { hide() } else { show() }
    }

    @objc private func show() {
        if !NSApp.isActive { previous = NSWorkspace.shared.frontmostApplication }
        if !NSScreen.screens.contains(where: { $0.visibleFrame.intersects(window.frame) }) {
            window.center()
        }
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
        library.focusRequest += 1
    }

    @objc private func hide() {
        window.orderOut(nil)
        NSApp.hide(nil)
        previous?.activate(options: [])
        previous = nil
    }

    private func handle(_ event: NSEvent) -> Bool {
        let flags = event.modifierFlags.intersection([.command, .option, .control, .shift])
        if flags == .command {
            switch event.charactersIgnoringModifiers {
            case "f": library.focusRequest += 1
            case "d":
                if let index = library.selection { library.toggle(library.results[index]) }
                else { library.say("Pick a face first.") }
            case "w": hide()
            case "q": NSApp.terminate(nil)
            case ",": settings()
            case "[": library.goBack()
            case "]": library.goForward()
            default: return false
            }
            return true
        }
        guard flags.isEmpty else { return false }
        let selected = library.selection
        switch Int(event.keyCode) {
        case kVK_Escape:
            if library.query.isEmpty { hide() } else { library.query = "" }
        case kVK_Return, kVK_ANSI_KeypadEnter:
            if !library.results.isEmpty { library.copy(library.results[selected ?? 0]) }
        case kVK_DownArrow: library.select(selected.map { $0 + 4 } ?? 0)
        case kVK_UpArrow: library.select((selected ?? 0) - 4)
        case kVK_LeftArrow, kVK_RightArrow:
            if !library.query.isEmpty && window.firstResponder is NSTextView { return false }
            library.select((selected ?? 0) + (Int(event.keyCode) == kVK_LeftArrow ? -1 : 1))
        default: return false
        }
        return true
    }

    @objc private func settings() {
        guard NSApp.modalWindow == nil else { return }
        NSApp.activate(ignoringOtherApps: true)
        let alert = NSAlert()
        alert.messageText = "Emoticon Paste"
        alert.informativeText = "Choose a shortcut to show or hide the picker."
        let view = NSView(frame: NSRect(x: 0, y: 0, width: 270, height: 90))
        let label = NSTextField(labelWithString: "Option + Command +")
        label.frame = NSRect(x: 0, y: 64, width: 150, height: 20)
        let letters = NSPopUpButton(frame: NSRect(x: 155, y: 60, width: 75, height: 26))
        letters.addItems(withTitles: HotKey.letters)
        letters.selectItem(withTitle: hotKey.letter.isEmpty ? "E" : hotKey.letter)
        let login = NSButton(checkboxWithTitle: "Open at Login", target: nil, action: nil)
        login.frame = NSRect(x: 0, y: 30, width: 260, height: 22)
        let service = SMAppService.mainApp
        let enabled = service.status == .enabled || service.status == .requiresApproval
        login.state = enabled ? .on : .off
        let hint = NSTextField(labelWithString: "Right-click the menu bar face to quit.")
        hint.frame = NSRect(x: 0, y: 0, width: 270, height: 20)
        [label, letters, login, hint].forEach { view.addSubview($0) }
        alert.accessoryView = view
        alert.addButton(withTitle: "Save")
        alert.addButton(withTitle: "Cancel")
        alert.addButton(withTitle: "Quit")
        let choice = alert.runModal()
        if choice == .alertThirdButtonReturn { NSApp.terminate(nil); return }
        guard choice == .alertFirstButtonReturn, let letter = letters.titleOfSelectedItem else { return }
        guard hotKey.register(letter) else {
            warn("That shortcut is in use. Try another letter.")
            return
        }
        UserDefaults.standard.set(letter, forKey: "letter")
        library.shortcut = "⌥⌘" + letter
        do {
            if enabled != (login.state == .on) {
                if enabled { try service.unregister() } else { try service.register() }
            }
            if service.status == .requiresApproval { SMAppService.openSystemSettingsLoginItems() }
        } catch {
            warn("Couldn't change Open at Login. Move the app to Applications and try again.")
        }
    }

    private func warn(_ message: String) {
        let alert = NSAlert()
        alert.messageText = message
        alert.runModal()
    }

    private func savePreview(_ name: String) {
        let view = window.contentView!
        view.layoutSubtreeIfNeeded()
        let bitmap = view.bitmapImageRepForCachingDisplay(in: view.bounds)!
        view.cacheDisplay(in: view.bounds, to: bitmap)
        let preview = URL(fileURLWithPath: "build/\(name).png")
        try? bitmap.representation(using: .png, properties: [:])?.write(to: preview)
    }

    // Send clicks only to the test window. Coordinates are points from its top left.
    private func click(x: CGFloat, y: CGFloat) async {
        let point = NSPoint(x: x, y: window.frame.height - y)
        for type in [NSEvent.EventType.leftMouseDown, .leftMouseUp] {
            let event = NSEvent.mouseEvent(with: type, location: point, modifierFlags: [],
                timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber,
                context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!
            NSApp.postEvent(event, atStart: false)
        }
        try? await Task.sleep(nanoseconds: 250_000_000)
    }

    private func testCategorySwitches() async {
        library.hideAfterCopy = false
        let folders = library.catalog.folders
        var failures = [String]()
        print("Testing category changes from the last tile")
        library.select(library.results.count - 1)
        try? await Task.sleep(nanoseconds: 800_000_000)
        for name in ["Animals", "Angry", "Love", "Surprised", "Party", "Playful"] + folders {
            print("Opening \(name)")
            let row = folders.firstIndex(of: name)!
            await click(x: 70, y: CGFloat(289 + row * 25))
            guard library.folder == name, !library.results.isEmpty,
                  library.results.allSatisfy({ $0.folder == name }) else {
                failures.append("Expected \(name), opened \(library.folder)")
                continue
            }
            if ["Animals", "Love", "Party"].contains(name) { savePreview("mac-preview-\(name)") }
            let first = library.results[0]
            print("Checking \(first.name)")
            library.clearRecent()
            await click(x: 280, y: 205)
            if library.recent.first != first.text {
                failures.append("\(name) expected \(first.name), copied \(library.recent.first ?? "nothing")")
            }
            print("\(name): \(library.results.count) faces, copied \(library.recent.first ?? "nothing")")
        }
        await click(x: 70, y: 164)
        if library.folder != Catalog.all { failures.append("Couldn't return to All Emoticons") }
        // Search updates the same grid without changing folders.
        for query in ["shrug", "table flip", ""] {
            print("Search: \(query)")
            library.query = query
            try? await Task.sleep(nanoseconds: 200_000_000)
            library.clearRecent()
            await click(x: 280, y: 205)
            if library.results.isEmpty || library.recent.first != library.results.first?.text {
                failures.append("Wrong first tile after searching for '\(query)'")
            }
        }
        if !failures.isEmpty {
            print(failures.joined(separator: "\n"))
            exit(1)
        }
        print("All 12 category clicks copied the expected face")
        library.hideAfterCopy = true
        library.clearRecent()
    }

    private func smokeTest() {
        precondition(!library.shortcut.isEmpty && window.isVisible)
        precondition(library.results.count == 609 && library.catalog.folders.count == 12)
        library.query = "SHRUG"
        let shrug = library.results[0]
        precondition(shrug.text == "¯\\_(ツ)_/¯")
        library.toggle(shrug)
        library.open(Catalog.stars)
        precondition(library.results.map(\.id) == [shrug.id])
        library.goBack()
        precondition(library.folder == Catalog.all)
        library.goForward()
        precondition(library.folder == Catalog.stars)
        let prefs = UserDefaults(suiteName: UUID().uuidString)!
        let board = NSPasteboard.withUniqueName()
        let test = try! Library(defaults: prefs, clipboard: board)
        test.hideAfterCopy = false
        test.toggle(shrug)
        test.copy(shrug)
        test.copy(shrug)
        precondition(board.string(forType: .string) == shrug.text && test.recent == [shrug.text])
        test.query = "applause"
        precondition(test.results.first?.name == "Clapping")
        for face in test.catalog.faces.prefix(45) { test.copy(face) }
        precondition(test.recent.count == 40)
        let restored = try! Library(defaults: prefs, clipboard: board)
        precondition(restored.favorites.contains(shrug.text) && !restored.hideAfterCopy)
        precondition(restored.recent == test.recent)
        board.releaseGlobally()
        // Exercise the registered shortcut handler without sending system keystrokes.
        var press: EventRef?
        precondition(CreateEvent(nil, OSType(kEventClassKeyboard), UInt32(kEventHotKeyPressed),
                                 GetCurrentEventTime(), 0, &press) == noErr)
        precondition(SendEventToEventTarget(press, GetApplicationEventTarget()) == noErr)
        precondition(!window.isVisible)
        precondition(SendEventToEventTarget(press, GetApplicationEventTarget()) == noErr)
        precondition(window.isVisible)
        ReleaseEvent(press)
        library.copy(shrug)
        precondition(!window.isVisible && library.recent.first == shrug.text)
        print("Passed on \(ProcessInfo.processInfo.operatingSystemVersionString): 609 faces, search, hotkey registration, clipboard, favorites, recent, settings, window")
        NSApp.terminate(nil)
    }
}
