# Lịch sử cập nhật RinKey (Changelog)

## [2.2.0] — 29/11/2026 (Giai đoạn 9 — Sửa hiển thị ComboBox Windows & Ra mắt RinKey macOS Universal)
- **Windows — Sửa lỗi hiển thị đúp `[Unicode, Unicode]` / `[Telex, Telex]`**: Chuẩn hóa `ComboBox` `ContentSite` trong `Controls.xaml` và thay `KeyValuePair` bằng `DropdownOption<T>` hiển thị gọn gàng đúng 1 nhãn duy nhất (`Unicode`, `Telex`, `TCVN3 (ABC)`...).
- **macOS Universal (`macos/`)**: Ra mắt phiên bản gốc viết bằng **Swift + AppKit + CGEventTap** đóng gói **Universal Binary (`arm64` + `x86_64`)** chạy mượt trên **mọi đời MacBook từ Intel macOS 10.15 Catalina tới Apple Silicon M1/M2/M3/M4** với đầy đủ tính năng: biểu tượng Menu Bar V xanh / E đỏ, chuẩn ngữ âm & hoàn nguyên phím đúp, bỏ dấu tự do từ đã gõ, gõ tắt, nhớ V/E theo từng ứng dụng, hỗ trợ AutoCAD for Mac, chuyển mã Clipboard, khởi động âm thầm (`LaunchAgent`) và tự kiểm thử `--selftest`.
- **GitHub Actions Đa nền tảng**: Nâng cấp `.github/workflows/build-release.yml` tự động build, tự kiểm thử và phát hành đồng thời cả **`RinKey_Setup_2.2.0.exe`** (Windows) lẫn **`RinKey_macOS_Universal_2.2.0.dmg`** (macOS) trong cùng một bản Release.

## [2.1.1] — 29/11/2026 (Giai đoạn 8b — Tắt thông báo mini khởi động & Chuẩn hóa GitHub Release)
- **Khởi động âm thầm (Silent Boot)**: Tắt hoàn toàn thông báo mini (balloon notification) khi Windows khởi động lại — RinKey tự chạy ngầm gọn gàng dưới khay hệ thống (icon chữ **V xanh**).
- **Hoàn thiện gói kho lưu trữ GitHub chuẩn mã nguồn mở**: Bổ sung `.gitattributes`, mẫu báo lỗi/đề xuất tính năng `.github/ISSUE_TEMPLATE/`, `README.md` gắn badge CI/CD & nút tải trực tiếp cho tài khoản **`duytien19952009-byte`**, và kịch bản **`PUSH_TO_GITHUB_1CLICK.bat`** ngay thư mục gốc.

## [2.1.0] — 29/11/2026 (Giai đoạn 8 — Rà soát toàn diện & Chống lỗi tương lai)
- **An toàn đa luồng & Chống mất cấu hình**: Khóa đồng bộ `SettingsService.StateSyncRoot` ngăn hoàn toàn lỗi `Collection was modified` khi lưu cấu hình nền song song với gõ phím/chỉnh sửa; tự tạo và phục hồi từ `settings.json.bak` nếu máy tắt đột ngột.
- **Tự phục hồi sau Sleep / Modern Standby & Mở khóa màn hình**: Lắng nghe `PowerModeChanged (Resume)` và `SessionSwitch (SessionUnlock)` để tự làm mới hook bàn phím và khay hệ thống — hết lỗi laptop ngủ dậy không gõ được tiếng Việt.
- **Hoàn thiện lõi gõ & Tương thích**: Bổ sung vần `uây` (`khuấy`, `nguấy`), bảo vệ phím số Numpad không kích nhầm dấu VNI, bật `ToUnicodeEx(..., wFlags: 4)` tránh hỏng dead-key bàn phím quốc tế, tối ưu cache bảng chuyển mã ngược `EncodingConverter` và dùng chuẩn `vi-VN` cho chữ hoa/thường.
- **Sửa rò rỉ tài nguyên & Đa màn hình**: Giải phóng triệt để toàn bộ đối tượng `Process` trong `CadFontEngine.RunDiagnostics`, định vị chính xác `TrayPopupWindow` trên màn hình phụ & mọi tỷ lệ DPI, hỗ trợ bật cửa sổ xuyên quyền Admin/User qua `RegisterWindowMessage` + `ChangeWindowMessageFilterEx`.
- **Bộ chạy thử & Tự kiểm thử tích hợp**: Tích hợp sẵn chế độ `--selftest` (75+ ca kiểm thử tự động), tệp `RUN_TEST_1CLICK.bat` và bước tự chạy kiểm thử trước khi đóng gói `Setup.exe` trên GitHub Actions.

## [2.0.0] — 29/11/2026 (Giai đoạn 7 — Luồng Hook độc lập & Mã nguồn mở GitHub)
- **Kiến trúc Luồng Hook Độc Lập (`Highest` Priority)**: Tách `WH_KEYBOARD_LL` ra khỏi luồng giao diện WPF sang luồng Win32 message-pump riêng, đọc phím bằng `Marshal.ReadInt32` không cấp phát bộ nhớ và chuyển toàn bộ nhận diện cửa sổ / CAD / `schtasks` sang luồng nền — loại bỏ triệt để độ trễ và giựt lag.
- **Sửa triệt để lỗi tự tắt Khởi động cùng Windows**: Tự động bật lại khóa `StartupApproved\Run` của Windows 10/11, tự sửa đường dẫn khi khởi động (Auto-Heal), và không tự thoát tiến trình khi đăng nhập Windows không có UAC.
- **Giao diện Fluent sắc nét & gọn gàng**: Bật ClearType Display, gói gọn tùy chọn nâng cao bằng `FluentExpander`, tự mở cửa sổ hiện có khi nháy đúp icon `RinKey.exe`.
- **Phân phối & GitHub CI/CD**: Tích hợp sẵn `.github/workflows/build-release.yml` tự động build `RinKey_Setup_2.0.0.exe` (Inno Setup 6) và `RinKey_Portable_2.0.0_win-x64.zip` (Self-Contained .NET 8 — không thiếu DLL trên mọi máy Windows).

## [1.4.0] — 29/11/2026 (Giai đoạn 6)
- Sửa lỗi đúp phím `ww → w`, `WW → W`, `[[ → [`, `]] → ]`, `aaa → aa`, `ass → as` và toàn bộ lỗi hoàn nguyên tương tự.
- Bổ sung tính năng **Bỏ dấu tự do cho từ đã gõ trước đó** (qua chuột, phím mũi tên, Backspace).

## [1.3.0] — 28/11/2026 (Giai đoạn 5)
- Viết lại bộ phân tích vần Tiếng Việt chuẩn ngữ âm (214/214 test Telex & VNI), sửa lỗi đặt dấu cuối từ (`suawr → sửa`, `luuw → lưu`, `duongfwd → đường`, `nguyenxe → nguyễn`...).
- Ra mắt Tab **CAD / MicroStation** (Font-Aware IME) + Tự Chẩn Đoán Hệ Thống.

## [1.2.0] — 28/11/2026 (Giai đoạn 4)
- Gửi phím nguyên tử 1 lần (`SendAtomicReplacement`), tăng tốc `Ctrl + Z`, cache Icon V/E & âm thanh WAV, bổ sung thẻ Donate Cafe (`6696669669` - MB Bank).

## [1.1.1] — 28/11/2026 (Giai đoạn 3)
- Chuẩn hóa Pack URI cho bản đóng gói Single-File, Local Mutex và ghi log lỗi tự động `%AppData%\RinKey\crash.log`.

## [1.1.0] — 28/11/2026 (Giai đoạn 2)
- Mở rộng Tab Phím tắt `F1–F12/Space (Reset RinKey)`, Tab Ứng dụng (IME Metro, IME Trình duyệt, Chế độ Game) và Tab Gõ tắt đa dòng.

## [1.0.0] — 25/11/2026 (Giai đoạn 1)
- Ra mắt RinKey với logo RV, icon khay hệ thống V xanh / E đỏ, 2 cơ chế Hook + IME, 18 bảng mã, 7 kiểu gõ, Dark Mode chuẩn Windows App Mode và chuyển mã Clipboard giữ định dạng RTF Word.
