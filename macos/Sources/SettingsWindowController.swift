import Cocoa

public final class RinSettingsWindowController: NSWindowController, NSTableViewDataSource, NSTableViewDelegate {
    private let tapService: RinKeyboardTapService
    private let onRefreshMenu: () -> Void

    private var segModeVE: NSSegmentedControl!
    private var popEncoding: NSPopUpButton!
    private var popMethod: NSPopUpButton!
    private var lblLiveBadge: NSTextField!
    private var lblAccessStatus: NSTextField!

    // Typing tab checkboxes
    private var chkSpell: NSButton!
    private var chkRestore: NSButton!
    private var chkFreeTone: NSButton!
    private var chkModern: NSButton!
    private var chkRetro: NSButton!
    private var chkAutoCap: NSButton!
    private var chkBrowserFix: NSButton!
    private var txtTypingSandbox: NSTextField!

    // Hotkey & System tab controls
    private var popHotkey: NSPopUpButton!
    private var chkLogin: NSButton!
    private var chkSound: NSButton!

    // Macro tab controls (Interactive NSTableView!)
    private var chkMacroOn: NSButton!
    private var chkMacroOffV: NSButton!
    private var chkMacroTab: NSButton!
    private var chkMacroEnter: NSButton!
    private var txtMacroTrigger: NSTextField!
    private var txtMacroReplace: NSTextField!
    private var lblMacroCount: NSTextField!
    private var tblMacros: NSTableView!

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
            contentRect: NSRect(x: 0, y: 0, width: 740, height: 565),
            styleMask: [.titled, .closable, .miniaturizable, .resizable],
            backing: .buffered,
            defer: false
        )
        win.minSize = NSSize(width: 700, height: 540)
        win.title = "RinKey v\(RinSystemMacService.version) — Bộ gõ Tiếng Việt cho macOS"
        win.titlebarAppearsTransparent = true
        win.isOpaque = false
        win.backgroundColor = NSColor.windowBackgroundColor.withAlphaComponent(0.92)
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
        let root = NSVisualEffectView(frame: win.contentView!.bounds)
        root.material = .underWindowBackground
        root.blendingMode = .behindWindow
        root.state = .active
        root.autoresizingMask = [.width, .height]
        win.contentView = root

        // Top Floating Liquid Glass Command Capsule (Grouped Control Clusters)
        let headerBox = makeCardBox(frame: NSRect(x: 16, y: 478, width: 708, height: 72), cornerRadius: 16)
        headerBox.autoresizingMask = [.width, .minYMargin]
        root.addSubview(headerBox)

        headerBox.addSubview(makeLabel("CHẾ ĐỘ GÕ", frame: NSRect(x: 14, y: 43, width: 95, height: 16), size: 10.5, secondary: true))
        segModeVE = NSSegmentedControl(labels: ["V · Vie", "E · Eng"], trackingMode: .selectOne, target: self, action: #selector(onModeVEChanged))
        segModeVE.frame = NSRect(x: 14, y: 13, width: 202, height: 26)
        headerBox.addSubview(segModeVE)

        headerBox.addSubview(makeClusterDivider(x: 223, height: 42, containerHeight: 72))

        headerBox.addSubview(makeLabel("BẢNG MÃ", frame: NSRect(x: 234, y: 43, width: 120, height: 16), size: 10.5, secondary: true))
        popEncoding = NSPopUpButton(frame: NSRect(x: 232, y: 13, width: 184, height: 26), pullsDown: false)
        for enc in RinEncoding.allCases { popEncoding.addItem(withTitle: enc.displayName) }
        popEncoding.target = self
        popEncoding.action = #selector(onEncodingChanged)
        headerBox.addSubview(popEncoding)

        headerBox.addSubview(makeClusterDivider(x: 423, height: 42, containerHeight: 72))

        headerBox.addSubview(makeLabel("KIỂU GÕ", frame: NSRect(x: 433, y: 43, width: 120, height: 16), size: 10.5, secondary: true))
        popMethod = NSPopUpButton(frame: NSRect(x: 431, y: 13, width: 168, height: 26), pullsDown: false)
        for m in RinInputMethod.allCases { popMethod.addItem(withTitle: m.displayName) }
        popMethod.target = self
        popMethod.action = #selector(onMethodChanged)
        headerBox.addSubview(popMethod)

        let divRight = makeClusterDivider(x: 606, height: 42, containerHeight: 72)
        divRight.autoresizingMask = [.minXMargin]
        headerBox.addSubview(divRight)

        lblLiveBadge = makeLabel("● Đang bật V", frame: NSRect(x: 612, y: 16, width: 84, height: 22), size: 12, secondary: false)
        lblLiveBadge.font = NSFont.boldSystemFont(ofSize: 12)
        lblLiveBadge.alignment = .right
        lblLiveBadge.autoresizingMask = [.minXMargin]
        headerBox.addSubview(lblLiveBadge)

        // Accessibility permission status banner
        lblAccessStatus = makeLabel("", frame: NSRect(x: 18, y: 448, width: 550, height: 20), size: 12, secondary: true)
        lblAccessStatus.autoresizingMask = [.width, .minYMargin]
        root.addSubview(lblAccessStatus)

        let btnAccess = NSButton(title: "Cấp quyền Trợ năng...", target: self, action: #selector(onOpenAccessibility))
        btnAccess.bezelStyle = .rounded
        btnAccess.frame = NSRect(x: 576, y: 443, width: 148, height: 28)
        btnAccess.autoresizingMask = [.minXMargin, .minYMargin]
        root.addSubview(btnAccess)

        // Main TabView (6 clean tabs)
        let tabs = NSTabView(frame: NSRect(x: 16, y: 14, width: 708, height: 424))
        tabs.autoresizingMask = [.width, .height]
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
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 684, height: 378))

        let card = makeCardBox(frame: NSRect(x: 12, y: 142, width: 660, height: 224))
        card.autoresizingMask = [.width, .minYMargin]
        v.addSubview(card)

        chkSpell = makeCheckbox("Kiểm tra chính tả tiếng Việt thông minh (tránh bỏ dấu nhầm tiếng Anh & code)", y: 188, in: card)
        chkRestore = makeCheckbox("Tự động phục hồi từ sai chính tả khi bấm Space / Tab / Enter (win, law, teams...)", y: 158, in: card)
        chkFreeTone = makeCheckbox("Cho phép đặt dấu tự do ở cuối từ (suawr → sửa, nuwocs → nước, giwx → giữ)", y: 128, in: card)
        chkModern = makeCheckbox("Đặt dấu kiểu mới: oà, oè, uý (thay vì òa, òe, úy)", y: 98, in: card)
        chkRetro = makeCheckbox("Bỏ dấu tự do cho từ đã gõ trước đó (qua chuột, phím mũi tên, Backspace)", y: 68, in: card)
        chkAutoCap = makeCheckbox("Tự động viết hoa chữ cái đầu câu", y: 38, in: card)
        chkBrowserFix = makeCheckbox("Tối ưu thanh địa chỉ Safari, Chrome, Edge, Arc & Spotlight", y: 10, in: card)

        v.addSubview(makeLabel("✍ Khung thử gõ nhanh (thử: suawr → sửa, nuwocs → nước, giwx → giữ, arr[0] → arr[0]):",
                               frame: NSRect(x: 14, y: 112, width: 560, height: 18), size: 11.5, secondary: true))

        let btnClearTest = NSButton(title: "Xoá trắng", target: self, action: #selector(onClearTypingTest))
        btnClearTest.bezelStyle = .rounded
        btnClearTest.frame = NSRect(x: 588, y: 108, width: 84, height: 24)
        v.addSubview(btnClearTest)

        txtTypingSandbox = NSTextField(frame: NSRect(x: 12, y: 16, width: 660, height: 88))
        txtTypingSandbox.stringValue = "Hom nay toi di hoc va sua ban ve tren MacBook"
        txtTypingSandbox.lineBreakMode = .byWordWrapping
        txtTypingSandbox.autoresizingMask = [.width, .height]
        v.addSubview(txtTypingSandbox)

        item.view = v
        return item
    }

    private func buildSystemTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "system")
        item.label = "Phím tắt & Hệ thống"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 684, height: 378))

        let hkCard = makeCardBox(frame: NSRect(x: 12, y: 242, width: 660, height: 122))
        hkCard.autoresizingMask = [.width, .minYMargin]
        v.addSubview(hkCard)

        hkCard.addSubview(makeLabel("Phím tắt chuyển nhanh V ↔ E:", frame: NSRect(x: 16, y: 84, width: 220, height: 22), size: 13))
        popHotkey = NSPopUpButton(frame: NSRect(x: 240, y: 80, width: 230, height: 26), pullsDown: false)
        for p in RinSwitchHotkeyPreset.allCases { popHotkey.addItem(withTitle: p.displayName) }
        popHotkey.target = self
        popHotkey.action = #selector(onHotkeyChanged)
        hkCard.addSubview(popHotkey)

        hkCard.addSubview(makeLabel("• Tổ hợp cố định: Control + Shift + Option + Command + F1 (Bật V) / F2 (Tắt E)",
                                    frame: NSRect(x: 16, y: 44, width: 620, height: 18), size: 11.5, secondary: true))
        hkCard.addSubview(makeLabel("• Phục hồi ngay từ đang gõ thành chuỗi phím gốc: nhấn phím Esc",
                                    frame: NSRect(x: 16, y: 18, width: 620, height: 18), size: 11.5, secondary: true))

        let sysCard = makeCardBox(frame: NSRect(x: 12, y: 140, width: 660, height: 88))
        sysCard.autoresizingMask = [.width, .minYMargin]
        v.addSubview(sysCard)

        chkLogin = makeCheckbox("Tự động khởi động âm thầm cùng macOS (LaunchAgent — không hiện thông báo mini)", y: 50, in: sysCard)
        chkSound = makeCheckbox("Phát 2 âm thanh khác nhau khi chuyển V (Tiếng Việt) / E (Tiếng Anh)", y: 18, in: sysCard)

        let btnSoundTest = NSButton(title: "🔊 Nghe thử", target: self, action: #selector(onPreviewSound))
        btnSoundTest.bezelStyle = .rounded
        btnSoundTest.frame = NSRect(x: 542, y: 14, width: 102, height: 26)
        sysCard.addSubview(btnSoundTest)

        let btnReset = NSButton(title: "↻ Khởi động lại bộ lọc phím (Reset Tap)", target: self, action: #selector(onResetTap))
        btnReset.bezelStyle = .rounded
        btnReset.frame = NSRect(x: 12, y: 84, width: 268, height: 32)
        v.addSubview(btnReset)

        let btnSelfTest = NSButton(title: "🧪 Tự kiểm thử 130+ ca test", target: self, action: #selector(onRunSelfTest))
        btnSelfTest.bezelStyle = .rounded
        btnSelfTest.frame = NSRect(x: 290, y: 84, width: 196, height: 32)
        v.addSubview(btnSelfTest)

        let btnMacUpdate = NSButton(title: "☁ Kiểm tra cập nhật", target: self, action: #selector(onCheckUpdateMac))
        btnMacUpdate.bezelStyle = .rounded
        btnMacUpdate.frame = NSRect(x: 496, y: 84, width: 176, height: 32)
        v.addSubview(btnMacUpdate)

        item.view = v
        return item
    }

    private func buildMacroTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "macro")
        item.label = "Gõ tắt"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 684, height: 378))

        chkMacroOn = makeCheckbox("Cho phép gõ tắt (tự khớp chữ HOA / thường thông minh)", y: 344, in: v)
        chkMacroOffV = makeCheckbox("Vẫn cho phép gõ tắt khi đang ở chế độ Tiếng Anh (E)", y: 318, in: v)

        chkMacroTab = NSButton(checkboxWithTitle: "Mở rộng bằng phím Tab", target: self, action: #selector(onCheckboxToggled))
        chkMacroTab.frame = NSRect(x: 16, y: 290, width: 220, height: 22)
        v.addSubview(chkMacroTab)

        chkMacroEnter = NSButton(checkboxWithTitle: "Mở rộng bằng phím Enter", target: self, action: #selector(onCheckboxToggled))
        chkMacroEnter.frame = NSRect(x: 248, y: 290, width: 220, height: 22)
        v.addSubview(chkMacroEnter)

        lblMacroCount = makeLabel("0 mục", frame: NSRect(x: 540, y: 292, width: 130, height: 18), size: 11.5, secondary: true)
        lblMacroCount.alignment = .right
        v.addSubview(lblMacroCount)

        v.addSubview(makeLabel("Từ viết tắt:", frame: NSRect(x: 16, y: 260, width: 120, height: 18), size: 11.5, secondary: true))
        txtMacroTrigger = NSTextField(frame: NSRect(x: 16, y: 232, width: 130, height: 25))
        txtMacroTrigger.placeholderString = "VD: vn"
        v.addSubview(txtMacroTrigger)

        v.addSubview(makeLabel("Nội dung mở rộng:", frame: NSRect(x: 158, y: 260, width: 220, height: 18), size: 11.5, secondary: true))
        txtMacroReplace = NSTextField(frame: NSRect(x: 158, y: 232, width: 356, height: 25))
        txtMacroReplace.placeholderString = "VD: Việt Nam"
        v.addSubview(txtMacroReplace)

        let btnAdd = NSButton(title: "+ Thêm / Lưu", target: self, action: #selector(onAddMacro))
        btnAdd.bezelStyle = .rounded
        btnAdd.frame = NSRect(x: 522, y: 230, width: 92, height: 28)
        v.addSubview(btnAdd)

        let btnDel = NSButton(title: "Xoá", target: self, action: #selector(onDeleteMacro))
        btnDel.bezelStyle = .rounded
        btnDel.frame = NSRect(x: 616, y: 230, width: 58, height: 28)
        v.addSubview(btnDel)

        // Real interactive NSTableView inside NSScrollView!
        let scroll = NSScrollView(frame: NSRect(x: 16, y: 16, width: 654, height: 204))
        scroll.hasVerticalScroller = true
        scroll.borderType = .bezelBorder
        scroll.autoresizingMask = [.width, .height]

        tblMacros = NSTableView(frame: scroll.bounds)
        tblMacros.usesAlternatingRowBackgroundColors = true
        tblMacros.rowHeight = 24

        let colTrig = NSTableColumn(identifier: NSUserInterfaceItemIdentifier("trigger"))
        colTrig.title = "Từ viết tắt"
        colTrig.width = 150
        tblMacros.addTableColumn(colTrig)

        let colRep = NSTableColumn(identifier: NSUserInterfaceItemIdentifier("replacement"))
        colRep.title = "Nội dung mở rộng"
        colRep.width = 480
        tblMacros.addTableColumn(colRep)

        tblMacros.dataSource = self
        tblMacros.delegate = self
        scroll.documentView = tblMacros
        v.addSubview(scroll)

        item.view = v
        return item
    }

    private func buildAppsCadTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "apps")
        item.label = "Ứng dụng & CAD"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 684, height: 378))

        chkPerApp = makeCheckbox("Tự động nhớ trạng thái V / E riêng cho từng ứng dụng macOS", y: 340, in: v)
        chkCadOn = makeCheckbox("Bật chế độ nhận diện AutoCAD / MicroStation / phần mềm CAD trên macOS", y: 310, in: v)

        v.addSubview(makeLabel("Chế độ bảng mã CAD:", frame: NSRect(x: 16, y: 270, width: 160, height: 22), size: 12.5))
        popCadPreset = NSPopUpButton(frame: NSRect(x: 180, y: 266, width: 320, height: 26), pullsDown: false)
        for p in RinCadPresetMac.allCases { popCadPreset.addItem(withTitle: p.displayName) }
        popCadPreset.target = self
        popCadPreset.action = #selector(onCadPresetChanged)
        v.addSubview(popCadPreset)

        v.addSubview(makeLabel("Từ khóa nhận diện ứng dụng CAD (phân tách bằng dấu phẩy):", frame: NSRect(x: 16, y: 228, width: 480, height: 18), size: 11.5, secondary: true))
        txtCadBundles = NSTextField(frame: NSRect(x: 16, y: 198, width: 652, height: 25))
        v.addSubview(txtCadBundles)

        v.addSubview(makeLabel("Danh sách Bundle ID loại trừ (tự tắt Tiếng Việt & khóa phím chuyển trong Terminal/Game):", frame: NSRect(x: 16, y: 160, width: 620, height: 18), size: 11.5, secondary: true))
        txtExcludedBundles = NSTextField(frame: NSRect(x: 16, y: 76, width: 652, height: 76))
        v.addSubview(txtExcludedBundles)

        let btnSaveApps = NSButton(title: "✓ Lưu cấu hình Ứng dụng & CAD", target: self, action: #selector(onSaveAppsCad))
        btnSaveApps.bezelStyle = .rounded
        btnSaveApps.frame = NSRect(x: 454, y: 28, width: 214, height: 32)
        v.addSubview(btnSaveApps)

        item.view = v
        return item
    }

    private func buildConverterTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "convert")
        item.label = "Chuyển mã"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 684, height: 378))

        v.addSubview(makeLabel("Nguồn:", frame: NSRect(x: 16, y: 340, width: 55, height: 22), size: 12.5))
        popConvSrc = NSPopUpButton(frame: NSRect(x: 72, y: 336, width: 185, height: 26), pullsDown: false)
        for e in RinEncoding.allCases { popConvSrc.addItem(withTitle: e.displayName) }
        popConvSrc.selectItem(at: RinEncoding.tcvn3Abc.rawValue)
        v.addSubview(popConvSrc)

        let btnSwap = NSButton(title: "⇄", target: self, action: #selector(onSwapConvertEncodings))
        btnSwap.bezelStyle = .rounded
        btnSwap.frame = NSRect(x: 266, y: 335, width: 44, height: 28)
        v.addSubview(btnSwap)

        v.addSubview(makeLabel("Đích:", frame: NSRect(x: 322, y: 340, width: 45, height: 22), size: 12.5))
        popConvDst = NSPopUpButton(frame: NSRect(x: 368, y: 336, width: 185, height: 26), pullsDown: false)
        for e in RinEncoding.allCases { popConvDst.addItem(withTitle: e.displayName) }
        popConvDst.selectItem(at: RinEncoding.unicode.rawValue)
        v.addSubview(popConvDst)

        let btnClip = NSButton(title: "📋 Chuyển mã Clipboard", target: self, action: #selector(onConvertClipboard))
        btnClip.bezelStyle = .rounded
        btnClip.frame = NSRect(x: 16, y: 294, width: 186, height: 30)
        v.addSubview(btnClip)

        let btnNoAccent = NSButton(title: "Bỏ dấu Clipboard", target: self, action: #selector(onRemoveAccentsClipboard))
        btnNoAccent.bezelStyle = .rounded
        btnNoAccent.frame = NSRect(x: 208, y: 294, width: 144, height: 30)
        v.addSubview(btnNoAccent)

        let btnPaste = NSButton(title: "📥 Dán", target: self, action: #selector(onPasteSandbox))
        btnPaste.bezelStyle = .rounded
        btnPaste.frame = NSRect(x: 358, y: 294, width: 76, height: 30)
        v.addSubview(btnPaste)

        let btnCopy = NSButton(title: "📤 Sao chép", target: self, action: #selector(onCopySandbox))
        btnCopy.bezelStyle = .rounded
        btnCopy.frame = NSRect(x: 438, y: 294, width: 98, height: 30)
        v.addSubview(btnCopy)

        let btnBox = NSButton(title: "⚡ Chuyển mã khung", target: self, action: #selector(onConvertTextBox))
        btnBox.bezelStyle = .rounded
        btnBox.frame = NSRect(x: 540, y: 294, width: 132, height: 30)
        v.addSubview(btnBox)

        txtConvBox = NSTextField(frame: NSRect(x: 16, y: 18, width: 654, height: 264))
        txtConvBox.placeholderString = "Dán văn bản TCVN3 / VNI / VIQR / Unicode vào đây để chuyển mã trực tiếp..."
        txtConvBox.autoresizingMask = [.width, .height]
        v.addSubview(txtConvBox)

        item.view = v
        return item
    }

    private func buildAboutTab() -> NSTabViewItem {
        let item = NSTabViewItem(identifier: "about")
        item.label = "Thông tin & Donate"
        let v = NSView(frame: NSRect(x: 0, y: 0, width: 684, height: 378))

        if let logoPath = Bundle.main.path(forResource: "RinKey_Logo", ofType: "png"),
           let logoImg = NSImage(contentsOfFile: logoPath) {
            let iv = NSImageView(frame: NSRect(x: 16, y: 300, width: 60, height: 60))
            iv.image = logoImg
            v.addSubview(iv)
        }

        let titleLbl = makeLabel("RinKey v\(RinSystemMacService.version) — Universal macOS (Intel & Apple Silicon)",
                                 frame: NSRect(x: 88, y: 332, width: 580, height: 24), size: 16)
        titleLbl.font = NSFont.boldSystemFont(ofSize: 16)
        v.addSubview(titleLbl)
        v.addSubview(makeLabel("Tương thích mọi đời MacBook từ macOS 10.15 Catalina tới macOS 15+ · \(RinSystemMacService.buildDate)",
                               frame: NSRect(x: 88, y: 310, width: 580, height: 18), size: 12, secondary: true))

        let copyLbl = makeLabel(RinSystemMacService.copyrightNotice, frame: NSRect(x: 16, y: 260, width: 652, height: 32), size: 12.5)
        copyLbl.font = NSFont.systemFont(ofSize: 12.5, weight: .semibold)
        v.addSubview(copyLbl)

        let btnFb = NSButton(title: "Facebook: \(RinSystemMacService.facebookUrl)", target: self, action: #selector(onOpenFacebook))
        btnFb.bezelStyle = .rounded
        btnFb.frame = NSRect(x: 16, y: 220, width: 330, height: 28)
        v.addSubview(btnFb)

        let btnGh = NSButton(title: "GitHub: github.com/RinPT95/RinKey", target: self, action: #selector(onOpenGitHub))
        btnGh.bezelStyle = .rounded
        btnGh.frame = NSRect(x: 356, y: 220, width: 240, height: 28)
        v.addSubview(btnGh)

        // Donate Box
        let donateBox = makeCardBox(frame: NSRect(x: 16, y: 112, width: 652, height: 94))
        donateBox.borderColor = NSColor.systemOrange
        donateBox.borderWidth = 1.2
        v.addSubview(donateBox)

        let dTitle = makeLabel("☕ Donate ủng hộ Cafe — MB Bank (Ngân hàng Quân đội)", frame: NSRect(x: 16, y: 62, width: 460, height: 20), size: 13)
        dTitle.font = NSFont.boldSystemFont(ofSize: 13)
        dTitle.textColor = NSColor.systemOrange
        donateBox.addSubview(dTitle)

        let dAcct = makeLabel("Số tài khoản: \(RinSystemMacService.donateAccount)  ·  Chủ TK: Tiến Phạm",
                              frame: NSRect(x: 16, y: 34, width: 460, height: 22), size: 14.5)
        dAcct.font = NSFont.boldSystemFont(ofSize: 14.5)
        donateBox.addSubview(dAcct)

        donateBox.addSubview(makeLabel("Cảm ơn bạn đã ủng hộ phần mềm RinKey!",
                                       frame: NSRect(x: 16, y: 12, width: 460, height: 16), size: 11.5, secondary: true))

        btnCopyDonate = NSButton(title: "📋 Sao chép STK", target: self, action: #selector(onCopyDonate))
        btnCopyDonate.bezelStyle = .rounded
        btnCopyDonate.frame = NSRect(x: 506, y: 30, width: 130, height: 32)
        donateBox.addSubview(btnCopyDonate)

        let historyScroll = NSScrollView(frame: NSRect(x: 16, y: 12, width: 652, height: 90))
        historyScroll.hasVerticalScroller = true
        historyScroll.borderType = .bezelBorder
        historyScroll.drawsBackground = false
        historyScroll.autoresizingMask = [.width]

        let historyView = NSTextView(frame: NSRect(x: 0, y: 0, width: 634, height: 90))
        historyView.isEditable = false
        historyView.isSelectable = true
        historyView.drawsBackground = false
        historyView.isVerticallyResizable = true
        historyView.isHorizontallyResizable = false
        historyView.minSize = NSSize(width: 0, height: 90)
        historyView.maxSize = NSSize(width: CGFloat.greatestFiniteMagnitude, height: CGFloat.greatestFiniteMagnitude)
        historyView.autoresizingMask = [.width]
        historyView.textContainer?.widthTracksTextView = true
        historyView.textContainer?.containerSize = NSSize(width: 634, height: CGFloat.greatestFiniteMagnitude)
        historyView.font = NSFont.systemFont(ofSize: 11.2)
        historyView.textColor = .secondaryLabelColor
        historyView.textContainerInset = NSSize(width: 6, height: 5)
        historyView.string = """
Lịch sử cập nhật đầy đủ (22 phiên bản: v1.0.0 → v\(RinSystemMacService.version)):
• v2.9.0 (16/12/2026): Nâng cấp toàn diện giao diện chuẩn Liquid Glass UI (Optical Refractive Glass UI) trên Windows & macOS: kính mờ đa tầng, viền khúc xạ Specular Rim 45°, hình học bo góc đồng tâm Concentric Squircle, thanh công cụ nổi Floating Glass Capsules, đồng bộ 26 icon vector kính bán trong suốt Duo-Tone, Logo RV quang học mới nền trong suốt 100%, chuyển động đàn hồi cubic-bezier(0.22, 1, 0.36, 1) mượt nhạy tức thì, bảo toàn 100% tính năng & đóng gói dưới 20 MB.
• v2.8.7 (15/12/2026): Sửa triệt để lỗi cập nhật 2 kênh, kiểm toán & triệt tiêu 23 lỗi tồn đọng (đồng bộ đa luồng RinSettingsStore, CFGetTypeID Accessibility, đồng hồ đơn điệu uptimeNanoseconds, FIFO gõ tắt trên macOS & Windows) và khóa tự động chống hồi quy.
• v2.8.6 (14/12/2026): Sửa triệt để lỗi script PowerShell 5.1, chuẩn hóa chạy an toàn trên đường dẫn Tiếng Việt & thiết lập cổng khóa hồi quy tự động.
• v2.8.5 (14/12/2026): Sửa triệt để lỗi nhảy tên liên hệ vào ô chat Zalo/Messenger, tăng tốc nhận diện Tiếng Việt 0ms & tự nhận diện/cài đặt Font bản vẽ CAD (.dwg/.dxf/.dgn).
• v2.8.4 (11/12/2026): Gõ tự do viết tắt có Đ (QĐ, BĐS, HĐND), nhận diện Tiếng Việt ngay phím đầu tiên & hiệu ứng thu phóng cửa sổ.
• v2.8.3 (08/12/2026): Giao diện 2026 Bento 3D Glassmorphism, Logo RV mới & đồng bộ 3 bề mặt tương tác.
• v2.8.2 (07/12/2026): Bản vá ổn định gõ Tiếng Việt liên tục trên trình duyệt & ứng dụng.
• v2.8.1 (06/12/2026): Khay hệ thống Flyout Menu bật ngang & tự động dọn tệp tạm bản cũ.
• v2.8.0 (06/12/2026): Tách phím Móc/Trăng Custom, khôi phục Eng→Vie Alt+Z, chuyển mã RTF đa bảng mã & xác minh kép Google Fonts.
• v2.7.0 (05/12/2026): Khôi phục dấu E→V, từ điển 201 cụm từ, Quản lý Font & Google Fonts, Gõ tắt từ xa, bảo vệ ô mật khẩu & x64/x86.
• v2.6.0 (04/12/2026): Giao diện Fluent 2 Hiện đại & Gọn nhẹ, cửa sổ nổi IME Composition & tự khôi phục từ tiếng Anh.
• v2.5.0 (01/12/2026): Đồng bộ kho GitHub RinPT95/RinKey & tối ưu thanh địa chỉ Chrome/Edge/Excel.
• v2.4.0 (29/11/2026): Mở rộng hỗ trợ MicroStation V8, đồng bộ VERSION duy nhất & nâng cấp Admin-Safe.
• v2.3.0 (29/11/2026): Tốc độ gõ Turbo với Raw Input 0ms & luồng macOS CFRunLoop độc lập.
• v2.2.0 (29/11/2026): Ra mắt bản macOS Universal (Intel & Apple Silicon M1–M4) & tối ưu Dark Mode.
• v2.1.0 (29/11/2026): Gõ tắt O(1) lock-free, tự phục hồi Hook sau Sleep/Hibernate & khởi động âm thầm --minimized.
• v2.0.0 (29/11/2026): Tách luồng bàn phím ưu tiên cao độc lập khỏi UI, Task Scheduler không hỏi UAC & CI/CD.
• v1.4.0 (29/11/2026): Hoàn nguyên phím đúp thông minh & bỏ dấu tự do cho từ đã gõ khi lùi con trỏ.
• v1.3.0 (28/11/2026): Đặt dấu tự do cuối từ & Tab chuyên dụng CAD / MicroStation (V7/SE/V8i/CE).
• v1.2.0 (28/11/2026): Gửi phím nguyên tử chống nuốt ký tự, thông tin tác giả & Donate.
• v1.1.0 (28/11/2026): Phím tắt F1–F12, gõ tắt đa dòng tự khớp HOA/thường & quy tắc riêng từng ứng dụng.
• v1.0.0 (25/11/2026): Phiên bản khởi tạo RinKey: Telex, VNI, VIQR, 18 bảng mã Tiếng Việt & Dark Mode.
"""
        historyScroll.documentView = historyView
        v.addSubview(historyScroll)

        item.view = v
        return item
    }

    // MARK: - NSTableViewDataSource & Delegate (Interactive Macro Table)

    public func numberOfRows(in tableView: NSTableView) -> Int {
        return RinSettingsStore.shared.settings.macros.count
    }

    public func tableView(_ tableView: NSTableView, viewFor tableColumn: NSTableColumn?, row: Int) -> NSView? {
        let macros = RinSettingsStore.shared.settings.macros
        guard row >= 0 && row < macros.count else { return nil }
        let entry = macros[row]
        let isTrig = tableColumn?.identifier.rawValue == "trigger"
        let text = isTrig ? entry.trigger : entry.replacement

        let lbl = NSTextField(labelWithString: text)
        lbl.font = isTrig ? NSFont.boldSystemFont(ofSize: 12.5) : NSFont.systemFont(ofSize: 12.5)
        lbl.lineBreakMode = .byTruncatingTail
        return lbl
    }

    public func tableViewSelectionDidChange(_ notification: Notification) {
        let row = tblMacros.selectedRow
        let macros = RinSettingsStore.shared.settings.macros
        if row >= 0 && row < macros.count {
            txtMacroTrigger.stringValue = macros[row].trigger
            txtMacroReplace.stringValue = macros[row].replacement
        }
    }

    // MARK: - Sync & Actions

    public func syncUI() {
        let s = RinSettingsStore.shared.settings
        let isV = tapService.isVietnameseActive
        segModeVE.selectedSegment = isV ? 0 : 1
        lblLiveBadge.stringValue = isV ? "● Vie" : "● Eng"
        lblLiveBadge.textColor = isV ? NSColor.systemGreen : NSColor.systemRed

        if s.encoding.rawValue < popEncoding.numberOfItems { popEncoding.selectItem(at: s.encoding.rawValue) }
        if s.inputMethod.rawValue < popMethod.numberOfItems { popMethod.selectItem(at: s.inputMethod.rawValue) }

        let trusted = RinSystemMacService.isAccessibilityTrusted(prompt: false)
        lblAccessStatus.stringValue = trusted
            ? "● Quyền Trợ năng (Accessibility): Đã kích hoạt — Luồng CGEventTap độc lập đang hoạt động"
            : "⚠ Chưa cấp quyền Trợ năng (Accessibility) — Bấm nút bên phải để bật gõ Tiếng Việt"
        lblAccessStatus.textColor = trusted ? NSColor.systemGreen : NSColor.systemOrange

        chkSpell.state = s.spellCheck ? .on : .off
        chkRestore.state = s.restoreWrongSpelling ? .on : .off
        chkFreeTone.state = s.freeTonePlacement ? .on : .off
        chkModern.state = s.modernTonePlacement ? .on : .off
        chkRetro.state = s.retroactiveAccenting ? .on : .off
        chkAutoCap.state = s.autoCapitalizeSentence ? .on : .off
        chkBrowserFix.state = s.fixBrowserAutocomplete ? .on : .off

        if s.switchHotkey.rawValue < popHotkey.numberOfItems { popHotkey.selectItem(at: s.switchHotkey.rawValue) }
        chkLogin.state = RinSystemMacService.isLaunchAtLoginEnabled() ? .on : .off
        chkSound.state = s.playSwitchSound ? .on : .off

        chkMacroOn.state = s.macroEnabled ? .on : .off
        chkMacroOffV.state = s.allowMacroWhenVietnameseOff ? .on : .off
        chkMacroTab.state = s.macroTriggerOnTab ? .on : .off
        chkMacroEnter.state = s.macroTriggerOnEnter ? .on : .off
        lblMacroCount.stringValue = "\(s.macros.count) mục"
        tblMacros?.reloadData()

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
        s.freeTonePlacement = chkFreeTone.state == .on
        s.modernTonePlacement = chkModern.state == .on
        s.retroactiveAccenting = chkRetro.state == .on
        s.autoCapitalizeSentence = chkAutoCap.state == .on
        s.fixBrowserAutocomplete = chkBrowserFix.state == .on
        s.playSwitchSound = chkSound.state == .on
        s.macroEnabled = chkMacroOn.state == .on
        s.allowMacroWhenVietnameseOff = chkMacroOffV.state == .on
        s.macroTriggerOnTab = chkMacroTab.state == .on
        s.macroTriggerOnEnter = chkMacroEnter.state == .on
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

    @objc private func onClearTypingTest() {
        txtTypingSandbox.stringValue = ""
        window?.makeFirstResponder(txtTypingSandbox)
    }

    @objc private func onPreviewSound() {
        RinSystemMacService.playSwitchTone(vietnamese: tapService.isVietnameseActive)
    }

    @objc private func onHotkeyChanged() {
        if let hk = RinSwitchHotkeyPreset(rawValue: popHotkey.indexOfSelectedItem) {
            RinSettingsStore.shared.settings.switchHotkey = hk
            RinSettingsStore.shared.saveDebounced()
            tapService.syncFromSettings()
        }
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
        tapService.syncFromSettings()
        syncUI()
    }

    @objc private func onDeleteMacro() {
        let sel = tblMacros.selectedRow
        let trig = txtMacroTrigger.stringValue.trimmingCharacters(in: .whitespaces)
        if sel >= 0 && sel < RinSettingsStore.shared.settings.macros.count {
            RinSettingsStore.shared.settings.macros.remove(at: sel)
        } else if !trig.isEmpty {
            RinSettingsStore.shared.settings.macros.removeAll { $0.trigger.caseInsensitiveCompare(trig) == .orderedSame }
        }
        txtMacroTrigger.stringValue = ""
        txtMacroReplace.stringValue = ""
        RinSettingsStore.shared.saveNow()
        tapService.syncFromSettings()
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

    @objc private func onSwapConvertEncodings() {
        let s = popConvSrc.indexOfSelectedItem
        popConvSrc.selectItem(at: popConvDst.indexOfSelectedItem)
        popConvDst.selectItem(at: s)
    }

    @objc private func onPasteSandbox() {
        if let s = NSPasteboard.general.string(forType: .string) {
            txtConvBox.stringValue = s
        }
    }

    @objc private func onCopySandbox() {
        let s = txtConvBox.stringValue
        guard !s.isEmpty else { return }
        let pb = NSPasteboard.general
        pb.clearContents()
        pb.setString(s, forType: .string)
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
        btnCopyDonate.title = "✓ Đã sao chép!"
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.6) { [weak self] in
            self?.btnCopyDonate.title = "📋 Sao chép STK"
        }
    }

    // MARK: - UI Factory Helpers

    private func makeCardBox(frame: NSRect, cornerRadius: CGFloat = 14) -> NSBox {
        let box = NSBox(frame: frame)
        box.boxType = .custom
        box.titlePosition = .noTitle
        box.contentViewMargins = .zero
        box.cornerRadius = cornerRadius
        box.fillColor = NSColor(name: nil) { appearance in
            let isDark = appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
            return isDark
                ? NSColor(calibratedRed: 0.08, green: 0.12, blue: 0.20, alpha: 0.62)
                : NSColor(calibratedWhite: 1.0, alpha: 0.74)
        }
        box.borderColor = NSColor(name: nil) { appearance in
            let isDark = appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
            return isDark
                ? NSColor(calibratedWhite: 1.0, alpha: 0.22)
                : NSColor(calibratedRed: 0.05, green: 0.38, blue: 0.60, alpha: 0.24)
        }
        box.borderWidth = 1
        box.wantsLayer = true

        // Top 1px inner specular refraction highlight along the upper glass rim
        let innerW = max(12, frame.width - cornerRadius * 2)
        let innerY = max(0, frame.height - 3.0)
        let sheen = NSBox(frame: NSRect(x: cornerRadius - 1, y: innerY, width: innerW, height: 1))
        sheen.boxType = .custom
        sheen.titlePosition = .noTitle
        sheen.contentViewMargins = .zero
        sheen.borderWidth = 0
        sheen.fillColor = NSColor(name: nil) { appearance in
            let isDark = appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
            return NSColor(calibratedWhite: 1.0, alpha: isDark ? 0.28 : 0.85)
        }
        sheen.autoresizingMask = [.width, .minYMargin]
        box.addSubview(sheen)
        return box
    }

    private func makeClusterDivider(x: CGFloat, height: CGFloat, containerHeight: CGFloat) -> NSBox {
        let div = NSBox(frame: NSRect(x: x, y: (containerHeight - height) / 2.0, width: 1, height: height))
        div.boxType = .custom
        div.titlePosition = .noTitle
        div.contentViewMargins = .zero
        div.borderWidth = 0
        div.fillColor = NSColor.separatorColor.withAlphaComponent(0.60)
        return div
    }

    private func makeLabel(_ text: String, frame: NSRect, size: CGFloat, secondary: Bool = false) -> NSTextField {
        let lbl = NSTextField(wrappingLabelWithString: text)
        lbl.frame = frame
        lbl.font = NSFont.systemFont(ofSize: size)
        lbl.textColor = secondary ? NSColor.secondaryLabelColor : NSColor.labelColor
        return lbl
    }

    private func makeCheckbox(_ title: String, y: CGFloat, in container: NSView) -> NSButton {
        let btn = NSButton(checkboxWithTitle: title, target: self, action: #selector(onCheckboxToggled))
        btn.frame = NSRect(x: 16, y: y, width: container.bounds.width - 32, height: 22)
        btn.autoresizingMask = [.width]
        container.addSubview(btn)
        return btn
    }
}
