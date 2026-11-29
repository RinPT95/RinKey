import Cocoa

public final class RinSettingsWindowController: NSWindowController {
    private let tapService: RinKeyboardTapService
    private let onRefreshMenu: () -> Void

    private var segModeVE: NSSegmentedControl!
    private var popEncoding: NSPopUpButton!
    private var popMethod: NSPopUpButton!
    private var lblAccessStatus: NSTextField!

    // Typing tab checkboxes
    private var chkSpell: NSButton!
    private var chkRestore: NSButton!
    private var chkModern: NSButton!
    private var chkRetro: NSButton!
    private var chkAutoCap: NSButton!
    private var chkBrowserFix: NSButton!

    // Hotkey & System tab controls
    private var popHotkey: NSPopUpButton!
    private var chkLogin: NSButton!
    private var chkSound: NSButton!
    private var txtColorV: NSTextField!
    private var txtColorE: NSTextField!

    // Macro tab controls
    private var chkMacroOn: NSButton!
    private var chkMacroOffV: NSButton!
    private var txtMacroTrigger: NSTextField!
    private var txtMacroReplace: NSTextField!
    private var lblMacroList: NSTextField!

    // Apps & CAD tab controls
    private var chkPerApp: NSButton!
    private var chkCadOn: NSButton!
    private var popCadPreset: NSPopUpButton!
    private var txtCadBundles: NSTextField!
    private var txtExcludedBundles: NSTextField!

    // Converter tab controls
    private var popConvSrc: NSPopUpButton!
    private var popConvDst: NSPopUpButton!
    private var txtConvBox: NSTextField!

    private var btnCopyDonate: NSButton!

    public init(tapService: RinKeyboardTapService, onRefreshMenu: @escaping () -> Void) {
        self.tapService = tapService
        self.onRefreshMenu = onRefreshMenu

        let win = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 680, height: 530),
            styleMask: [.titled, .closable, .miniaturizable],
            backing: .buffered,
            defer: false
        )
        win.title = "RinKey \(RinSystemMacService.version) — Bộ gõ Tiếng Việt cho macOS"
        win.center()
        win.isReleasedWhenClosed = false

        super.init(window: win)
        buildUI(in: win)
        syncUI()
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) not supported") }

    public func showAndFocus() {
        syncUI()
        window?.center()
        window?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    private func buildUI(in win: NSWindow) {
        let root = NSView(frame: win.contentView!.bounds)
        root.autoresizingMask = [.width, .height]
        win.contentView = root

        // Top quick control bar
        let headerBox = NSBox(frame: NSRect(x: 16, y: 446, width: 648, height: 70))
        headerBox.boxType = .custom
        headerBox.cornerRadius = 10
        headerBox.fillColor = NSColor.controlBackgroundColor
        headerBox.borderColor = NSColor.separatorColor
        headerBox.borderWidth = 1
        root.addSubview(headerBox)

        let lblVE = makeLabel("Chế độ:", frame: NSRect(x: 14, y: 40, width: 80, height: 18), size: 11, secondary: true)
        headerBox.addSubview(lblVE)
        segModeVE = NSSegmentedControl(labels: ["V (Tiếng Việt)", "E (Tiếng Anh)"], trackingMode: .selectOne, target: self, action: #selector(onModeVEChanged))
        segModeVE.frame = NSRect(x: 14, y: 12, width: 196, height: 26)
        headerBox.addSubview(segModeVE)

        headerBox.addSubview(makeLabel("Bảng mã:", frame: NSRect(x: 226, y: 40, width: 120, height: 18), size: 11, secondary: true))
        popEncoding = NSPopUpButton(frame: NSRect(x: 224, y: 12, width: 195, height: 26), pullsDown: false)
        for enc in RinEncoding.allCases { popEncoding.addItem(withTitle: enc.displayName) }
        popEncoding.target = self
        popEncoding.action = #selector(onEncodingChanged)
        headerBox.addSubview(popEncoding)

        headerBox.addSubview(makeLabel("Kiểu gõ:", frame: NSRect(x: 436, y: 40, width: 120, height: 18), size: 11, secondary: true))
        popMethod = NSPopUpButton(frame: NSRect(x: 434, y: 12, width: 196, height: 26), pullsDown: false)
        for m in RinInputMethod.allCases { popMethod.addItem(withTitle: m.displayName) }
        popMethod.target = self
        popMethod.action = #selector(onMethodChanged)
        headerBox.addSubview(popMethod)

        // Accessibility permission status banner
        lblAccessStatus = makeLabel("", frame: NSRect(x: 18, y: 420, width: 500, height: 18), size: 11.5, secondary: true)
        root.addSubview(lblAccessStatus)

        let btnAccess = NSButton(title: "Cấp quyền Trợ năng...", target: self, action: #selector(onOpenAccessibility))
        btnAccess.bezelStyle = .rounded
        btnAccess.frame = NSRect(x: 520, y: 414, width: 144, height: 26)
        root.addSubview(btnAccess)

        // Main TabView (6 clean tabs)
        let tabs = NSTabView(frame: NSRect(x: 16, y: 16, width: 648, height: 394))
        tabs.addTabViewItem(buildTypingTab())
        tabs.addTabViewItem(buildSystemTab())
        tabs.addTabViewItem(buildMacroTab())
        tabs.addTabViewItem(buildAppsCadTab())
        tabs.addTabViewItem(buildConverterTab())
        tabs.addTabViewItem(buildAboutTab())
        root.addSubview(tabs)
    }

    private func buildTypingTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "typing")
        item.label = "Gõ phím"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 620, height: 350))

        chkSpell = makeCheckbox("Kiểm tra chính tả tiếng Việt (tránh bỏ dấu nhầm từ tiếng Anh)", y: 312, in: v)
        chkRestore = makeCheckbox("Tự động phục hồi từ sai chính tả khi bấm Space / Tab / Enter", y: 282, in: v)
        chkModern = makeCheckbox("Đặt dấu kiểu mới: oà, oè, uý (thay vì òa, òe, úy)", y: 252, in: v)
        chkRetro = makeCheckbox("Bỏ dấu tự do cho từ đã gõ trước đó (qua chuột, phím mũi tên, Backspace)", y: 222, in: v)
        chkAutoCap = makeCheckbox("Tự động viết hoa chữ cái đầu câu", y: 192, in: v)
        chkBrowserFix = makeCheckbox("Sửa lỗi gợi ý thanh địa chỉ Safari, Chrome, Edge, Arc, Spotlight", y: 162, in: v)

        v.addSubview(makeLabel("Khung thử gõ tiếng Việt & bỏ dấu tự do (thử: suawr → sửa, ww → w, khuayas → khuấy):",
                               frame: NSRect(x: 16, y: 120, width: 588, height: 18), size: 11.5, secondary: true))
        let testBox = NSTextField(frame: NSRect(x: 16, y: 32, width: 588, height: 82))
        testBox.stringValue = "Hom nay toi di hoc va sua ban ve tren MacBook"
        testBox.lineBreakMode = .byWordWrapping
        v.addSubview(testBox)

        item.view = v
        return item
    }

    private func buildSystemTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "system")
        item.label = "Phím tắt & Hệ thống"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 620, height: 350))

        v.addSubview(makeLabel("Phím tắt chuyển nhanh V ↔ E:", frame: NSRect(x: 16, y: 312, width: 220, height: 22), size: 13))
        popHotkey = NSPopUpButton(frame: NSRect(x: 240, y: 308, width: 220, height: 26), pullsDown: false)
        for p in RinSwitchHotkeyPreset.allCases { popHotkey.addItem(withTitle: p.displayName) }
        popHotkey.target = self
        popHotkey.action = #selector(onHotkeyChanged)
        v.addSubview(popHotkey)

        v.addSubview(makeLabel("• Phím tắt cố định: Control + Shift + Option + Command + F1 (Bật V) / F2 (Tắt E)",
                               frame: NSRect(x: 16, y: 278, width: 590, height: 20), size: 11.5, secondary: true))
        v.addSubview(makeLabel("• Phục hồi từ đang gõ thành phím gốc: nhấn phím Esc",
                               frame: NSRect(x: 16, y: 256, width: 590, height: 20), size: 11.5, secondary: true))

        chkLogin = makeCheckbox("Tự động khởi động âm thầm cùng macOS (LaunchAgent — không hiện thông báo mini)", y: 214, in: v)
        chkSound = makeCheckbox("Phát 2 âm thanh khác nhau khi chuyển V (Tiếng Việt) / E (Tiếng Anh)", y: 184, in: v)

        v.addSubview(makeLabel("Màu Icon chữ V (Hex):", frame: NSRect(x: 16, y: 136, width: 145, height: 22), size: 12.5))
        txtColorV = NSTextField(frame: NSRect(x: 164, y: 134, width: 90, height: 24))
        v.addSubview(txtColorV)

        v.addSubview(makeLabel("Màu Icon chữ E (Hex):", frame: NSRect(x: 274, y: 136, width: 145, height: 22), size: 12.5))
        txtColorE = NSTextField(frame: NSRect(x: 422, y: 134, width: 90, height: 24))
        v.addSubview(txtColorE)

        let btnColors = NSButton(title: "Áp dụng màu", target: self, action: #selector(onApplyColors))
        btnColors.bezelStyle = .rounded
        btnColors.frame = NSRect(x: 520, y: 132, width: 92, height: 28)
        v.addSubview(btnColors)

        let btnReset = NSButton(title: "Khởi động lại bộ lọc phím (Reset Tap)", target: self, action: #selector(onResetTap))
        btnReset.bezelStyle = .rounded
        btnReset.frame = NSRect(x: 16, y: 76, width: 260, height: 30)
        v.addSubview(btnReset)

        let btnSelfTest = NSButton(title: "Tự kiểm thử 82 ca test", target: self, action: #selector(onRunSelfTest))
        btnSelfTest.bezelStyle = .rounded
        btnSelfTest.frame = NSRect(x: 284, y: 76, width: 162, height: 30)
        v.addSubview(btnSelfTest)

        let btnMacUpdate = NSButton(title: "Kiểm tra cập nhật", target: self, action: #selector(onCheckUpdateMac))
        btnMacUpdate.bezelStyle = .rounded
        btnMacUpdate.frame = NSRect(x: 454, y: 76, width: 150, height: 30)
        v.addSubview(btnMacUpdate)

        item.view = v
        return item
    }

    private func buildMacroTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "macro")
        item.label = "Gõ tắt"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 620, height: 350))

        chkMacroOn = makeCheckbox("Cho phép gõ tắt (kích hoạt bằng Space hoặc Tab)", y: 312, in: v)
        chkMacroOffV = makeCheckbox("Vẫn cho phép gõ tắt khi đang ở chế độ Tiếng Anh (E)", y: 284, in: v)

        v.addSubview(makeLabel("Từ viết tắt:", frame: NSRect(x: 16, y: 248, width: 110, height: 18), size: 11.5, secondary: true))
        txtMacroTrigger = NSTextField(frame: NSRect(x: 16, y: 222, width: 120, height: 24))
        v.addSubview(txtMacroTrigger)

        v.addSubview(makeLabel("Nội dung thay thế:", frame: NSRect(x: 148, y: 248, width: 200, height: 18), size: 11.5, secondary: true))
        txtMacroReplace = NSTextField(frame: NSRect(x: 148, y: 222, width: 320, height: 24))
        v.addSubview(txtMacroReplace)

        let btnAdd = NSButton(title: "Thêm", target: self, action: #selector(onAddMacro))
        btnAdd.bezelStyle = .rounded
        btnAdd.frame = NSRect(x: 478, y: 220, width: 64, height: 28)
        v.addSubview(btnAdd)

        let btnDel = NSButton(title: "Xoá", target: self, action: #selector(onDeleteMacro))
        btnDel.bezelStyle = .rounded
        btnDel.frame = NSRect(x: 546, y: 220, width: 60, height: 28)
        v.addSubview(btnDel)

        lblMacroList = makeLabel("", frame: NSRect(x: 16, y: 20, width: 588, height: 188), size: 12, secondary: false)
        lblMacroList.isSelectable = true
        v.addSubview(lblMacroList)

        item.view = v
        return item
    }

    private func buildAppsCadTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "apps")
        item.label = "Ứng dụng & CAD"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 620, height: 350))

        chkPerApp = makeCheckbox("Tự động nhớ trạng thái V/E riêng cho từng ứng dụng macOS", y: 312, in: v)
        chkCadOn = makeCheckbox("Bật chế độ nhận diện AutoCAD / phần mềm CAD cho macOS", y: 282, in: v)

        v.addSubview(makeLabel("Chế độ bảng mã CAD:", frame: NSRect(x: 16, y: 244, width: 160, height: 22), size: 12.5))
        popCadPreset = NSPopUpButton(frame: NSRect(x: 180, y: 240, width: 280, height: 26), pullsDown: false)
        for p in RinCadPresetMac.allCases { popCadPreset.addItem(withTitle: p.displayName) }
        popCadPreset.target = self
        popCadPreset.action = #selector(onCadPresetChanged)
        v.addSubview(popCadPreset)

        v.addSubview(makeLabel("Từ khóa nhận diện ứng dụng CAD (phân tách dấu phẩy):", frame: NSRect(x: 16, y: 204, width: 420, height: 18), size: 11.5, secondary: true))
        txtCadBundles = NSTextField(frame: NSRect(x: 16, y: 176, width: 588, height: 24))
        v.addSubview(txtCadBundles)

        v.addSubview(makeLabel("Danh sách Bundle ID loại trừ (tự tắt Tiếng Việt, mỗi dòng hoặc dấu phẩy):", frame: NSRect(x: 16, y: 140, width: 500, height: 18), size: 11.5, secondary: true))
        txtExcludedBundles = NSTextField(frame: NSRect(x: 16, y: 78, width: 588, height: 56))
        v.addSubview(txtExcludedBundles)

        let btnSaveApps = NSButton(title: "Lưu cấu hình Ứng dụng & CAD", target: self, action: #selector(onSaveAppsCad))
        btnSaveApps.bezelStyle = .rounded
        btnSaveApps.frame = NSRect(x: 400, y: 34, width: 204, height: 30)
        v.addSubview(btnSaveApps)

        item.view = v
        return item
    }

    private func buildConverterTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "convert")
        item.label = "Chuyển mã"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 620, height: 350))

        v.addSubview(makeLabel("Nguồn:", frame: NSRect(x: 16, y: 312, width: 60, height: 22), size: 12.5))
        popConvSrc = NSPopUpButton(frame: NSRect(x: 78, y: 308, width: 175, height: 26), pullsDown: false)
        for e in RinEncoding.allCases { popConvSrc.addItem(withTitle: e.displayName) }
        popConvSrc.selectItem(at: RinEncoding.tcvn3Abc.rawValue)
        v.addSubview(popConvSrc)

        v.addSubview(makeLabel("Đích:", frame: NSRect(x: 274, y: 312, width: 45, height: 22), size: 12.5))
        popConvDst = NSPopUpButton(frame: NSRect(x: 320, y: 308, width: 175, height: 26), pullsDown: false)
        for e in RinEncoding.allCases { popConvDst.addItem(withTitle: e.displayName) }
        popConvDst.selectItem(at: RinEncoding.unicode.rawValue)
        v.addSubview(popConvDst)

        let btnClip = NSButton(title: "Chuyển mã Clipboard ngay", target: self, action: #selector(onConvertClipboard))
        btnClip.bezelStyle = .rounded
        btnClip.frame = NSRect(x: 16, y: 264, width: 200, height: 30)
        v.addSubview(btnClip)

        let btnNoAccent = NSButton(title: "Bỏ dấu Clipboard", target: self, action: #selector(onRemoveAccentsClipboard))
        btnNoAccent.bezelStyle = .rounded
        btnNoAccent.frame = NSRect(x: 226, y: 264, width: 150, height: 30)
        v.addSubview(btnNoAccent)

        let btnBox = NSButton(title: "Chuyển mã khung dưới", target: self, action: #selector(onConvertTextBox))
        btnBox.bezelStyle = .rounded
        btnBox.frame = NSRect(x: 386, y: 264, width: 180, height: 30)
        v.addSubview(btnBox)

        txtConvBox = NSTextField(frame: NSRect(x: 16, y: 32, width: 588, height: 216))
        txtConvBox.placeholderString = "Dán văn bản TCVN3 / VNI / Unicode vào đây để chuyển mã trực tiếp..."
        v.addSubview(txtConvBox)

        item.view = v
        return item
    }

    private func buildAboutTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "about")
        item.label = "Thông tin & Donate"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 620, height: 350))

        if let logoPath = Bundle.main.path(forResource: "RinKey_Logo", ofType: "png"),
           let logoImg = NSImage(contentsOfFile: logoPath) {
            let iv = NSImageView(frame: NSRect(x: 16, y: 274, width: 58, height: 58))
            iv.image = logoImg
            v.addSubview(iv)
        }

        let titleLbl = makeLabel("RinKey v\(RinSystemMacService.version) — Universal macOS (Intel & Apple Silicon)",
                                 frame: NSRect(x: 86, y: 304, width: 520, height: 24), size: 15.5)
        titleLbl.font = NSFont.boldSystemFont(ofSize: 15.5)
        v.addSubview(titleLbl)
        v.addSubview(makeLabel("Hỗ trợ mọi đời MacBook từ macOS 10.15 Catalina tới macOS 15+ · \(RinSystemMacService.buildDate)",
                               frame: NSRect(x: 86, y: 282, width: 520, height: 18), size: 11.5, secondary: true))

        let copyLbl = makeLabel(RinSystemMacService.copyrightNotice, frame: NSRect(x: 16, y: 234, width: 588, height: 32), size: 12.5)
        copyLbl.font = NSFont.systemFont(ofSize: 12.5, weight: .semibold)
        v.addSubview(copyLbl)

        let btnFb = NSButton(title: "Facebook: \(RinSystemMacService.facebookUrl)", target: self, action: #selector(onOpenFacebook))
        btnFb.bezelStyle = .rounded
        btnFb.frame = NSRect(x: 16, y: 196, width: 320, height: 28)
        v.addSubview(btnFb)

        let btnGh = NSButton(title: "GitHub: RinKey Open Source", target: self, action: #selector(onOpenGitHub))
        btnGh.bezelStyle = .rounded
        btnGh.frame = NSRect(x: 346, y: 196, width: 220, height: 28)
        v.addSubview(btnGh)

        // Donate Box
        let donateBox = NSBox(frame: NSRect(x: 16, y: 92, width: 588, height: 90))
        donateBox.boxType = .custom
        donateBox.cornerRadius = 10
        donateBox.fillColor = NSColor.controlBackgroundColor
        donateBox.borderColor = NSColor.systemOrange
        donateBox.borderWidth = 1.2
        v.addSubview(donateBox)

        let dTitle = makeLabel("☕ Donate ủng hộ Cafe — MB Bank (Ngân hàng Quân đội)", frame: NSRect(x: 14, y: 58, width: 420, height: 20), size: 13)
        dTitle.font = NSFont.boldSystemFont(ofSize: 13)
        dTitle.textColor = NSColor.systemOrange
        donateBox.addSubview(dTitle)

        let dAcct = makeLabel("Số tài khoản: \(RinSystemMacService.donateAccount)  ·  Chủ TK: Tiến Phạm",
                              frame: NSRect(x: 14, y: 30, width: 420, height: 22), size: 14)
        dAcct.font = NSFont.boldSystemFont(ofSize: 14)
        donateBox.addSubview(dAcct)

        donateBox.addSubview(makeLabel("Cảm ơn bạn đã ủng hộ phần mềm mã nguồn mở RinKey!",
                                       frame: NSRect(x: 14, y: 10, width: 420, height: 16), size: 11, secondary: true))

        btnCopyDonate = NSButton(title: "Sao chép STK", target: self, action: #selector(onCopyDonate))
        btnCopyDonate.bezelStyle = .rounded
        btnCopyDonate.frame = NSRect(x: 458, y: 26, width: 114, height: 32)
        donateBox.addSubview(btnCopyDonate)

        v.addSubview(makeLabel("Nhật ký v\(RinSystemMacService.version): Luồng CGEventTap độc lập siêu mượt, gửi gộp Unicode 1 lần, sửa phím xóa dấu z/0, chuẩn ngữ âm (sửa, lưu, đường, khuấy), hoàn nguyên phím đúp (ww → w), bỏ dấu tự do, hỗ trợ AutoCAD for Mac, tự phục hồi sau Sleep và khởi động âm thầm.",
                               frame: NSRect(x: 16, y: 18, width: 588, height: 62), size: 11.5, secondary: true))

        item.view = v
        return item
    }

    // MARK: - Sync & Actions

    public func syncUI() {
        let s = RinSettingsStore.shared.settings
        segModeVE.selectedSegment = tapService.isVietnameseActive ? 0 : 1
        if s.encoding.rawValue < popEncoding.numberOfItems { popEncoding.selectItem(at: s.encoding.rawValue) }
        if s.inputMethod.rawValue < popMethod.numberOfItems { popMethod.selectItem(at: s.inputMethod.rawValue) }

        let trusted = RinSystemMacService.isAccessibilityTrusted(prompt: false)
        lblAccessStatus.stringValue = trusted
            ? "● Quyền Trợ năng (Accessibility): Đã cấp quyền — RinKey đang hoạt động mượt mà"
            : "⚠ Chưa cấp quyền Trợ năng (Accessibility) — Bấm nút bên phải để bật gõ Tiếng Việt"
        lblAccessStatus.textColor = trusted ? NSColor.systemGreen : NSColor.systemOrange

        chkSpell.state = s.spellCheck ? .on : .off
        chkRestore.state = s.restoreWrongSpelling ? .on : .off
        chkModern.state = s.modernTonePlacement ? .on : .off
        chkRetro.state = s.retroactiveAccenting ? .on : .off
        chkAutoCap.state = s.autoCapitalizeSentence ? .on : .off
        chkBrowserFix.state = s.fixBrowserAutocomplete ? .on : .off

        if s.switchHotkey.rawValue < popHotkey.numberOfItems { popHotkey.selectItem(at: s.switchHotkey.rawValue) }
        chkLogin.state = RinSystemMacService.isLaunchAtLoginEnabled() ? .on : .off
        chkSound.state = s.playSwitchSound ? .on : .off
        txtColorV.stringValue = s.vietnameseColorHex
        txtColorE.stringValue = s.englishColorHex

        chkMacroOn.state = s.macroEnabled ? .on : .off
        chkMacroOffV.state = s.allowMacroWhenVietnameseOff ? .on : .off
        lblMacroList.stringValue = s.macros.isEmpty
            ? "(Chưa có từ gõ tắt nào)"
            : "Danh sách gõ tắt (\(s.macros.count) mục):\n" + s.macros.map { "• \($0.trigger)  →  \($0.replacement)" }.joined(separator: "\n")

        chkPerApp.state = s.autoRememberPerAppState ? .on : .off
        chkCadOn.state = s.cadEnabled ? .on : .off
        if s.cadPreset.rawValue < popCadPreset.numberOfItems { popCadPreset.selectItem(at: s.cadPreset.rawValue) }
        txtCadBundles.stringValue = s.cadBundleKeywords
        txtExcludedBundles.stringValue = s.excludedBundleIds.joined(separator: ", ")
    }

    @objc private func onModeVEChanged() {
        tapService.setVietnameseEnabled(segModeVE.selectedSegment == 0)
        onRefreshMenu()
    }

    @objc private func onEncodingChanged() {
        if let enc = RinEncoding(rawValue: popEncoding.indexOfSelectedItem) {
            RinSettingsStore.shared.settings.encoding = enc
            RinSettingsStore.shared.saveDebounced()
            tapService.syncFromSettings()
            onRefreshMenu()
        }
    }

    @objc private func onMethodChanged() {
        if let m = RinInputMethod(rawValue: popMethod.indexOfSelectedItem) {
            RinSettingsStore.shared.settings.inputMethod = m
            RinSettingsStore.shared.saveDebounced()
            tapService.syncFromSettings()
            onRefreshMenu()
        }
    }

    @objc private func onCheckboxToggled() {
        var s = RinSettingsStore.shared.settings
        s.spellCheck = chkSpell.state == .on
        s.restoreWrongSpelling = chkRestore.state == .on
        s.modernTonePlacement = chkModern.state == .on
        s.retroactiveAccenting = chkRetro.state == .on
        s.autoCapitalizeSentence = chkAutoCap.state == .on
        s.fixBrowserAutocomplete = chkBrowserFix.state == .on
        s.playSwitchSound = chkSound.state == .on
        s.macroEnabled = chkMacroOn.state == .on
        s.allowMacroWhenVietnameseOff = chkMacroOffV.state == .on
        s.autoRememberPerAppState = chkPerApp.state == .on
        s.cadEnabled = chkCadOn.state == .on

        let wantLogin = chkLogin.state == .on
        if wantLogin != RinSystemMacService.isLaunchAtLoginEnabled() {
            RinSystemMacService.setLaunchAtLogin(wantLogin)
            s.launchAtLogin = wantLogin
        }

        RinSettingsStore.shared.settings = s
        RinSettingsStore.shared.saveDebounced()
        tapService.syncFromSettings()
        onRefreshMenu()
    }

    @objc private func onHotkeyChanged() {
        if let hk = RinSwitchHotkeyPreset(rawValue: popHotkey.indexOfSelectedItem) {
            RinSettingsStore.shared.settings.switchHotkey = hk
            RinSettingsStore.shared.saveDebounced()
            tapService.syncFromSettings()
        }
    }

    @objc private func onApplyColors() {
        RinSettingsStore.shared.settings.vietnameseColorHex = txtColorV.stringValue.trimmingCharacters(in: .whitespaces)
        RinSettingsStore.shared.settings.englishColorHex = txtColorE.stringValue.trimmingCharacters(in: .whitespaces)
        RinSettingsStore.shared.saveNow()
        onRefreshMenu()
    }

    @objc private func onResetTap() {
        tapService.resetTap()
        syncUI()
    }

    @objc private func onCheckUpdateMac() {
        RinSystemMacService.checkForUpdates { hasNew, latest, urlStr, msg in
            let alert = NSAlert()
            alert.messageText = hasNew ? "Đã có RinKey v\(latest) mới!" : "Kiểm tra cập nhật RinKey"
            alert.informativeText = msg
            if hasNew {
                alert.addButton(withTitle: "Mở trang tải DMG")
                alert.addButton(withTitle: "Để sau")
                if alert.runModal() == .alertFirstButtonReturn, let u = URL(string: urlStr) {
                    NSWorkspace.shared.open(u)
                }
            } else {
                alert.runModal()
            }
        }
    }

    @objc private func onRunSelfTest() {
        let res = RinMacSelfTestRunner.runAll()
        let alert = NSAlert()
        alert.messageText = res.allPassed ? "RinKey macOS Self-Test: 100% ĐẠT" : "RinKey Self-Test: Có lỗi"
        alert.informativeText = res.report
        alert.runModal()
    }

    @objc private func onAddMacro() {
        let trig = txtMacroTrigger.stringValue.trimmingCharacters(in: .whitespaces)
        let rep = txtMacroReplace.stringValue
        guard !trig.isEmpty else { return }
        RinSettingsStore.shared.settings.macros.removeAll { $0.trigger.caseInsensitiveCompare(trig) == .orderedSame }
        RinSettingsStore.shared.settings.macros.append(RinMacroEntry(trigger: trig, replacement: rep))
        txtMacroTrigger.stringValue = ""
        txtMacroReplace.stringValue = ""
        RinSettingsStore.shared.saveNow()
        syncUI()
    }

    @objc private func onDeleteMacro() {
        let trig = txtMacroTrigger.stringValue.trimmingCharacters(in: .whitespaces)
        if !trig.isEmpty {
            RinSettingsStore.shared.settings.macros.removeAll { $0.trigger.caseInsensitiveCompare(trig) == .orderedSame }
        } else if !RinSettingsStore.shared.settings.macros.isEmpty {
            RinSettingsStore.shared.settings.macros.removeLast()
        }
        RinSettingsStore.shared.saveNow()
        syncUI()
    }

    @objc private func onCadPresetChanged() {
        if let p = RinCadPresetMac(rawValue: popCadPreset.indexOfSelectedItem) {
            RinSettingsStore.shared.settings.cadPreset = p
            RinSettingsStore.shared.saveDebounced()
            tapService.syncFromSettings()
        }
    }

    @objc private func onSaveAppsCad() {
        RinSettingsStore.shared.settings.cadBundleKeywords = txtCadBundles.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        let excluded = txtExcludedBundles.stringValue
            .components(separatedBy: CharacterSet(charactersIn: ",\n"))
            .map { $0.trimmingCharacters(in: .whitespaces) }
            .filter { !$0.isEmpty }
        RinSettingsStore.shared.settings.excludedBundleIds = excluded
        RinSettingsStore.shared.saveNow()
        tapService.syncFromSettings()
        syncUI()
    }

    @objc private func onConvertClipboard() {
        let src = RinEncoding(rawValue: popConvSrc.indexOfSelectedItem) ?? .tcvn3Abc
        let dst = RinEncoding(rawValue: popConvDst.indexOfSelectedItem) ?? .unicode
        let ok = RinEncodingConverter.convertPasteboard(from: src, to: dst)
        let alert = NSAlert()
        alert.messageText = ok ? "Đã chuyển mã Clipboard thành công!" : "Clipboard trống"
        alert.informativeText = ok ? "\(src.displayName) → \(dst.displayName)" : "Hãy copy đoạn văn bản cần chuyển mã trước."
        alert.runModal()
    }

    @objc private func onRemoveAccentsClipboard() {
        let ok = RinEncodingConverter.convertPasteboard(from: .unicode, to: .unicode, removeDiacritics: true)
        if ok {
            let alert = NSAlert()
            alert.messageText = "Đã bỏ dấu Tiếng Việt trong Clipboard!"
            alert.runModal()
        }
    }

    @objc private func onConvertTextBox() {
        let src = RinEncoding(rawValue: popConvSrc.indexOfSelectedItem) ?? .tcvn3Abc
        let dst = RinEncoding(rawValue: popConvDst.indexOfSelectedItem) ?? .unicode
        txtConvBox.stringValue = RinEncodingConverter.convert(txtConvBox.stringValue, from: src, to: dst)
    }

    @objc private func onOpenAccessibility() {
        _ = RinSystemMacService.isAccessibilityTrusted(prompt: true)
        RinSystemMacService.openAccessibilityPreferences()
    }

    @objc private func onOpenFacebook() {
        if let u = URL(string: RinSystemMacService.facebookUrl) { NSWorkspace.shared.open(u) }
    }

    @objc private func onOpenGitHub() {
        if let u = URL(string: RinSystemMacService.githubUrl) { NSWorkspace.shared.open(u) }
    }

    @objc private func onCopyDonate() {
        let pb = NSPasteboard.general
        pb.clearContents()
        pb.setString(RinSystemMacService.donateAccount, forType: .string)
        btnCopyDonate.title = "Đã sao chép!"
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.6) { [weak self] in
            self?.btnCopyDonate.title = "Sao chép STK"
        }
    }

    // MARK: - UI Factory Helpers

    private func makeLabel(_ text: String, frame: NSRect, size: CGFloat, secondary: Bool = false) -> NSTextField {
        let lbl = NSTextField(wrappingLabelWithString: text)
        lbl.frame = frame
        lbl.font = NSFont.systemFont(ofSize: size)
        lbl.textColor = secondary ? NSColor.secondaryLabelColor : NSColor.labelColor
        return lbl
    }

    private func makeCheckbox(_ title: String, y: CGFloat, in container: NSView) -> NSButton {
        let btn = NSButton(checkboxWithTitle: title, target: self, action: #selector(onCheckboxToggled))
        btn.frame = NSRect(x: 16, y: y, width: 588, height: 22)
        container.addSubview(btn)
        return btn
    }
}
