import Cocoa

public final class RinMacAppDelegate: NSObject, NSApplicationDelegate {
    private var statusItem: NSStatusItem!
    private let tapService = RinKeyboardTapService()
    private var settingsController: RinSettingsWindowController?
    private var accessPollTimer: Timer?

    public func applicationDidFinishLaunching(_ notification: Notification) {
        let startMinimized = CommandLine.arguments.contains("--minimized")

        setupStatusItem()

        tapService.onStateChanged = { [weak self] _, _, _ in
            self?.updateStatusIconAndMenu()
            self?.settingsController?.syncUI()
        }

        if RinSystemMacService.isAccessibilityTrusted(prompt: false) {
            _ = tapService.start()
        } else {
            // Poll silently until user grants Accessibility permission in System Settings
            startAccessibilityPoller()
            if !startMinimized {
                promptAccessibilityPermission()
            }
        }

        updateStatusIconAndMenu()

        // Silent background start when launched via LaunchAgent (--minimized), open Settings only on manual launch!
        if !startMinimized {
            openSettingsWindow()
        }
    }

    public func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        openSettingsWindow()
        return true
    }

    public func applicationWillTerminate(_ notification: Notification) {
        accessPollTimer?.invalidate()
        tapService.stop()
        RinSettingsStore.shared.saveNow()
    }

    private func setupStatusItem() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        updateStatusIconAndMenu()
    }

    private func updateStatusIconAndMenu() {
        let s = RinSettingsStore.shared.settings
        let isV = tapService.isVietnameseActive
        let hex = isV ? RinSystemMacService.brandColorVietnamese : RinSystemMacService.brandColorEnglish

        if let btn = statusItem.button {
            btn.image = RinSystemMacService.makeStatusBadgeImage(isVietnamese: isV, hexColor: hex)
            btn.toolTip = isV
                ? "RinKey [V - Tiếng Việt] · \(s.inputMethod.displayName) · \(tapService.currentEncoding.displayName)"
                : "RinKey [E - Tiếng Anh]"
        }

        let menu = NSMenu()
        let toggleTitle = isV ? "✓ Đang bật Tiếng Việt (V) — Chuyển sang Tiếng Anh (E)" : "Chuyển sang Tiếng Việt (V)"
        let toggleItem = NSMenuItem(title: toggleTitle, action: #selector(onToggleVE), keyEquivalent: "")
        toggleItem.target = self
        menu.addItem(toggleItem)

        menu.addItem(NSMenuItem.separator())

        // Input Methods submenu
        let methodItem = NSMenuItem(title: "Kiểu gõ: \(s.inputMethod.displayName)", action: nil, keyEquivalent: "")
        let methodMenu = NSMenu()
        for m in RinInputMethod.allCases {
            let mi = NSMenuItem(title: m.displayName, action: #selector(onSelectMethod(_:)), keyEquivalent: "")
            mi.target = self
            mi.tag = m.rawValue
            mi.state = (m == s.inputMethod) ? .on : .off
            methodMenu.addItem(mi)
        }
        methodItem.submenu = methodMenu
        menu.addItem(methodItem)

        // Encoding submenu
        let encItem = NSMenuItem(title: "Bảng mã: \(s.encoding.displayName)", action: nil, keyEquivalent: "")
        let encMenu = NSMenu()
        for e in RinEncoding.allCases {
            let ei = NSMenuItem(title: e.displayName, action: #selector(onSelectEncoding(_:)), keyEquivalent: "")
            ei.target = self
            ei.tag = e.rawValue
            ei.state = (e == s.encoding) ? .on : .off
            encMenu.addItem(ei)
        }
        encItem.submenu = encMenu
        menu.addItem(encItem)

        menu.addItem(NSMenuItem.separator())

        let spellItem = NSMenuItem(title: "Kiểm tra chính tả", action: #selector(onToggleSpell), keyEquivalent: "")
        spellItem.target = self
        spellItem.state = s.spellCheck ? .on : .off
        menu.addItem(spellItem)

        let retroItem = NSMenuItem(title: "Bỏ dấu tự do từ đã gõ", action: #selector(onToggleRetro), keyEquivalent: "")
        retroItem.target = self
        retroItem.state = s.retroactiveAccenting ? .on : .off
        menu.addItem(retroItem)

        let macroItem = NSMenuItem(title: "Cho phép gõ tắt", action: #selector(onToggleMacro), keyEquivalent: "")
        macroItem.target = self
        macroItem.state = s.macroEnabled ? .on : .off
        menu.addItem(macroItem)

        let loginItem = NSMenuItem(title: "Khởi động cùng macOS", action: #selector(onToggleLogin), keyEquivalent: "")
        loginItem.target = self
        loginItem.state = RinSystemMacService.isLaunchAtLoginEnabled() ? .on : .off
        menu.addItem(loginItem)

        menu.addItem(NSMenuItem.separator())

        let convItem = NSMenuItem(title: "Chuyển mã nhanh Clipboard (TCVN3 → Unicode)", action: #selector(onQuickConvertClipboard), keyEquivalent: "")
        convItem.target = self
        menu.addItem(convItem)

        let openItem = NSMenuItem(title: "Cài đặt RinKey...", action: #selector(onOpenSettings), keyEquivalent: ",")
        openItem.target = self
        menu.addItem(openItem)

        let resetItem = NSMenuItem(title: "Khởi động lại bộ lọc phím (Reset)", action: #selector(onResetTap), keyEquivalent: "")
        resetItem.target = self
        menu.addItem(resetItem)

        menu.addItem(NSMenuItem.separator())

        let quitItem = NSMenuItem(title: "Thoát RinKey", action: #selector(onQuit), keyEquivalent: "q")
        quitItem.target = self
        menu.addItem(quitItem)

        statusItem.menu = menu
    }

    private func startAccessibilityPoller() {
        accessPollTimer?.invalidate()
        accessPollTimer = Timer.scheduledTimer(withTimeInterval: 1.0, repeats: true) { [weak self] timer in
            guard let self = self else { timer.invalidate(); return }
            if RinSystemMacService.isAccessibilityTrusted(prompt: false) {
                if self.tapService.start() {
                    timer.invalidate()
                    self.accessPollTimer = nil
                    self.updateStatusIconAndMenu()
                    self.settingsController?.syncUI()
                }
            }
        }
    }

    private func promptAccessibilityPermission() {
        let alert = NSAlert()
        alert.messageText = "Cấp quyền Trợ năng (Accessibility) cho RinKey"
        alert.informativeText = "Để RinKey gõ được Tiếng Việt trên mọi ứng dụng macOS, hãy vào Cài đặt hệ thống → Quyền riêng tư & Bảo mật → Trợ năng (Accessibility) và bật công tắc cho RinKey.\n\nRinKey sẽ tự động kích hoạt ngay sau khi bạn bật quyền."
        alert.addButton(withTitle: "Mở Cài đặt Trợ năng")
        alert.addButton(withTitle: "Để sau")
        if alert.runModal() == .alertFirstButtonReturn {
            _ = RinSystemMacService.isAccessibilityTrusted(prompt: true)
            RinSystemMacService.openAccessibilityPreferences()
        }
    }

    private func openSettingsWindow() {
        if settingsController == nil {
            settingsController = RinSettingsWindowController(tapService: tapService) { [weak self] in
                self?.updateStatusIconAndMenu()
            }
        }
        settingsController?.showAndFocus()
    }

    @objc private func onToggleVE() {
        tapService.setVietnameseEnabled(!tapService.isVietnameseActive)
    }

    @objc private func onSelectMethod(_ sender: NSMenuItem) {
        if let m = RinInputMethod(rawValue: sender.tag) {
            RinSettingsStore.shared.settings.inputMethod = m
            RinSettingsStore.shared.saveDebounced()
        tapService.syncFromSettings()
            updateStatusIconAndMenu()
            settingsController?.syncUI()
        }
    }

    @objc private func onSelectEncoding(_ sender: NSMenuItem) {
        if let e = RinEncoding(rawValue: sender.tag) {
            RinSettingsStore.shared.settings.encoding = e
            RinSettingsStore.shared.saveDebounced()
            tapService.syncFromSettings()
            updateStatusIconAndMenu()
            settingsController?.syncUI()
        }
    }

    @objc private func onToggleSpell() {
        RinSettingsStore.shared.settings.spellCheck.toggle()
        RinSettingsStore.shared.saveDebounced()
        tapService.syncFromSettings()
        updateStatusIconAndMenu()
        settingsController?.syncUI()
    }

    @objc private func onToggleRetro() {
        RinSettingsStore.shared.settings.retroactiveAccenting.toggle()
        RinSettingsStore.shared.saveDebounced()
        tapService.syncFromSettings()
        updateStatusIconAndMenu()
        settingsController?.syncUI()
    }

    @objc private func onToggleMacro() {
        RinSettingsStore.shared.settings.macroEnabled.toggle()
        RinSettingsStore.shared.saveDebounced()
        tapService.syncFromSettings()
        updateStatusIconAndMenu()
        settingsController?.syncUI()
    }

    @objc private func onToggleLogin() {
        let next = !RinSystemMacService.isLaunchAtLoginEnabled()
        RinSystemMacService.setLaunchAtLogin(next)
        RinSettingsStore.shared.settings.launchAtLogin = next
        RinSettingsStore.shared.saveDebounced()
        updateStatusIconAndMenu()
        settingsController?.syncUI()
    }

    @objc private func onQuickConvertClipboard() {
        _ = RinEncodingConverter.convertPasteboard(from: .tcvn3Abc, to: .unicode)
    }

    @objc private func onOpenSettings() { openSettingsWindow() }
    @objc private func onResetTap() { tapService.resetTap() }
    @objc private func onQuit() { NSApp.terminate(nil) }
}
