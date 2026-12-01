# Lịch sử cập nhật RinKey (Changelog)

## [2.5.0] — 01/12/2026 (Giai đoạn 12 — Bản nâng cấp toàn diện, GitHub RinPT95 & Khóa nhận diện thương hiệu)
- **Chuyển đổi kho mã nguồn GitHub chính thức sang `https://github.com/RinPT95/RinKey`**: Cập nhật toàn bộ liên kết, bộ tự kiểm tra cập nhật (Windows & macOS), kịch bản `PUSH_TO_GITHUB_1CLICK.bat` và GitHub Actions CI/CD; tự động chuyển đổi cấu hình cũ trong `settings.json` sang kho mới `RinPT95/RinKey`.
- **Cố định màu nhận diện thương hiệu & Ẩn mục tùy biến màu**: Khóa cứng màu chuẩn biểu tượng khay hệ thống / Menu Bar (**V xanh lá `#16A34A`** / **E đỏ `#DC2626`**) và gỡ bỏ hoàn toàn khu vực tùy biến màu khỏi giao diện Hệ thống trên cả Windows lẫn macOS.
- **Hoàn thiện giao diện Tab Thông tin**: Sửa dứt điểm lỗi tiêu đề giai đoạn bị đè lên nhãn *Ngày cập nhật*, sửa lỗi cắt chữ ở liên kết GitHub bằng `TextWrapping="Wrap"`, và cập nhật đầy đủ trọn vẹn lịch sử phát triển từ **Giai đoạn 1 (`v1.0.0`) đến Giai đoạn 12 (`v2.5.0`)**.
- **Rà soát kiểm định toàn diện**: Kiểm tra đồng bộ toàn bộ 18 tệp C#, 10 tệp Swift, toàn bộ XAML/XML/Plist, MSBuild, Inno Setup, Shell/Batch scripts và tự kiểm thử 85+ ca test Windows + 82 ca test macOS.

## [2.4.1 / 2.4.2] — 29/11/2026 (Giai đoạn 11b — Cơ chế tự thay thế bản cũ chạy quyền Admin & Cố định DPI)
- Bổ sung thông điệp xuyên quyền UIPI `WM_EXIT_RINKEY` (`RINKEY_EXIT_FOR_UPDATE_V2`) và cờ `--replace` giúp bản mới hoặc trình cài đặt đóng sạch tiến trình RinKey cũ kể cả khi bản cũ đang chạy quyền Administrator.
- Sửa lỗi biên dịch `MSB4186` trong `RinKey.csproj`, thêm bộ giới hạn nhịp 3 giây cho tầng quét UI Automation CAD, sửa biến mở rộng trong `PUSH_TO_GITHUB_1CLICK.bat` và bổ sung nút kiểm tra cập nhật cho macOS.

## [2.4.0] — 29/11/2026 (Giai đoạn 11 — Hỗ trợ MicroStation V8, Tự đồng bộ VERSION & Sửa cắt chữ UI)
- Tích hợp chế độ riêng **`MicroStation V8 (Bản vẽ V8)`** (V8 2004 / V8 XM / DGN V8), nhận diện phiên bản MicroStation tự động (V7/SE/V8/V8i/CE), quét Font lai Win32 + UI Automation đọc cả Ribbon AutoCAD/MicroStation hiện đại và mở rộng danh sách tiến trình Địa chính (`gCadas`, `MapEdit`, `Vietas`, `QGIS`...).
- Tạo tệp nguồn duy nhất `VERSION` đồng bộ tự động cho MSBuild, Swift/Info.plist, Inno Setup, GitHub Actions và các tệp `.bat`; nâng cấp nút Kiểm tra cập nhật hỗ trợ tải và chạy thẳng `RinKey_Setup_*.exe`.
- Chuẩn hóa căn giữa dọc `PART_ContentHost` cho mọi `TextBox` và nới rộng nút `Hook`/`IME` bằng `MinWidth` chống cắt chữ trên mọi tỷ lệ DPI.

## [2.3.0] — 29/11/2026 (Giai đoạn 10 — Tối ưu Turbo Zero-Lag Windows & macOS)
- **Windows**: Thay thế hook chuột đồng bộ `WH_MOUSE_LL` bằng Win32 Raw Input bất đồng bộ (`WM_INPUT` / `RIDEV_INPUTSINK`) cho chuột 1000Hz–8000Hz & AutoCAD/MicroStation; thoát nhanh phím nhả (~5ns); dùng bộ đệm `SendInput` tái sử dụng không cấp phát rác GC; tuần tự hóa dán Clipboard CAD bằng `SemaphoreSlim`; ngừng vẽ lại `DataGrid` khi bật/tắt công tắc.
- **macOS Universal**: Chuyển `CGEventTap` sang luồng nền `CFRunLoop` ưu tiên `UserInteractive`, gửi gộp tới 20 ký tự UTF-16 trong 1 sự kiện `CGEvent`, cache cờ tốc độ cao, sửa phím xóa dấu `z`/`0` (`RinToneMark.none`) và bổ sung `applicationShouldHandleReopen`.

## [2.2.0] — 29/11/2026 (Giai đoạn 9 — Sửa ComboBox Windows & Ra mắt RinKey macOS Universal)
- Sửa triệt để lỗi hiển thị đúp `[Unicode, Unicode]` / `[Telex, Telex]` ở `ComboBox` Windows (`ContentSite` + `DropdownOption<T>`).
- Ra mắt phiên bản gốc cho macOS (`macos/`) viết bằng Swift + AppKit Universal Binary (`arm64` + `x86_64`) tương thích mọi đời MacBook từ Intel macOS 10.15 Catalina đến Apple Silicon M1–M4; nâng cấp GitHub Actions build song song Windows & macOS.

## [2.1.1] — 29/11/2026 (Giai đoạn 8b — Tắt thông báo mini khởi động & Chuẩn hóa GitHub)
- Tắt hoàn toàn thông báo mini (balloon notification) khi Windows khởi động lại — RinKey tự chạy ngầm gọn gàng dưới khay hệ thống.
- Hoàn thiện cấu trúc kho mã nguồn mở GitHub với `.gitattributes`, `.github/ISSUE_TEMPLATE/` và `PUSH_TO_GITHUB_1CLICK.bat`.

## [2.1.0] — 29/11/2026 (Giai đoạn 8 — An toàn đa luồng & Chống lỗi tương lai)
- Khóa đồng bộ `SettingsService.StateSyncRoot` chống lỗi `Collection was modified`, tự sao lưu và phục hồi `settings.json.bak` khi cúp điện đột ngột.
- Lắng nghe `PowerModeChanged (Resume)` và `SessionSwitch (SessionUnlock)` tự phục hồi hook bàn phím sau khi Laptop ngủ dậy.
- Bổ sung vần `uây` (`khuấy`, `nguấy`), bảo vệ phím số Numpad không kích nhầm dấu VNI, dùng `ToUnicodeEx(..., wFlags: 4)`, giải phóng handle `Process` trong chẩn đoán CAD, định vị Tray Popup đa màn hình High-DPI và tích hợp bộ tự kiểm thử `--selftest`.

## [2.0.0] — 29/11/2026 (Giai đoạn 7 — Luồng Hook riêng & Sửa Khởi động cùng Windows)
- Tách `WH_KEYBOARD_LL` sang luồng Win32 độc lập ưu tiên `Highest`, đọc cấu trúc phím không cấp phát (`Marshal.ReadInt32/ReadIntPtr`) và chuyển kiểm tra cửa sổ/CAD/`schtasks` sang luồng nền.
- Sửa triệt để lỗi tự tắt Khởi động cùng Windows bằng cách bật lại khóa `StartupApproved\Run` và tự sửa đường dẫn (Auto-Heal).
- Gói gọn tùy chọn nâng cao bằng `FluentExpander` và thiết lập GitHub Actions CI/CD tự đóng gói `Setup.exe`.

## [1.4.0] — 29/11/2026 (Giai đoạn 6 — Hoàn nguyên đúp phím & Bỏ dấu tự do từ đã gõ)
- Sửa dứt điểm lỗi đúp phím `ww → w`, `WW → W`, `[[ → [`, `]] → ]`, `aaa → aa`, `ass → as`.
- Bổ sung tính năng **Bỏ dấu tự do cho từ đã gõ trước đó** qua chuột, phím mũi tên và Backspace.

## [1.3.0] — 28/11/2026 (Giai đoạn 5 — Ngữ âm chuẩn & Tab CAD / MicroStation)
- Viết lại bộ phân tích vần Tiếng Việt đặt dấu cuối từ chuẩn xác (214/214 ca test Telex & VNI: `sửa`, `lưu`, `tửu`, `đường`, `nguyễn`, `hoặc`).
- Ra mắt Tab **CAD / MicroStation** (Font-Aware IME) và công cụ Tự Chẩn Đoán Hệ Thống.

## [1.2.0] — 28/11/2026 (Giai đoạn 4 — Gửi phím nguyên tử & Tối ưu phản hồi)
- Gửi phím nguyên tử 1 lần (`SendAtomicReplacement`), tăng tốc `Ctrl + Z`, lưu đệm sẵn icon V/E và âm thanh WAV, bổ sung thẻ Donate Cafe (`6696669669` - MB Bank).

## [1.1.1] — 28/11/2026 (Giai đoạn 3 — Đóng gói Single-File & Nhật ký lỗi)
- Chuẩn hóa Pack URI cho bản đóng gói 1 tệp Self-Contained Single-File, Local Mutex và ghi nhật ký chẩn đoán tự động tại `%AppData%\RinKey\crash.log`.

## [1.1.0] — 28/11/2026 (Giai đoạn 2 — Phím tắt F1–F12, Gõ tắt & Ứng dụng)
- Hoàn thiện Tab Phím tắt `F1–F12/Space (Reset RinKey)`, Tab Ứng dụng (IME Metro, IME Trình duyệt, Chế độ Game) và Tab Gõ tắt đa dòng.

## [1.0.0] — 25/11/2026 (Giai đoạn 1 — Phiên bản khởi tạo)
- Ra mắt RinKey với logo RV, icon khay hệ thống V xanh / E đỏ, 2 cơ chế Hook + IME, 18 bảng mã, 7 kiểu gõ, Dark Mode chuẩn Windows App Mode và chuyển mã Clipboard giữ định dạng RTF Word.
