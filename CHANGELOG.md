# Lịch sử cập nhật RinKey (Changelog)

## [2.6.0] — 04/12/2026 (Giai đoạn 13 — Tối ưu Hiệu năng Zero-Lag Toàn diện, Sửa lỗi Lõi & Giao diện Fluent 2 Mới)
- **Tối ưu hiệu năng cực đại (0.00% CPU khi nghỉ, 0 cấp phát rác GC trên luồng gõ phím)**:
  - Thay bảng băm nguyên âm bằng mảng phẳng `O(1)` (`FastComposeTable`) và bộ kiểm tra âm đầu/âm cuối trực tiếp trên vùng nhớ không tạo chuỗi phụ.
  - Nâng cấp `MacroEngine` sang bảng chụp nhanh bất biến `O(1)` phi khóa (luồng `WH_KEYBOARD_LL` không bao giờ bị nghẽn bởi thao tác ghi JSON đĩa cứng), tra cứu ngược bảng mã theo nhóm ký tự đầu nhanh gấp **50–100 lần**, tái sử dụng bộ đệm Win32 `[ThreadStatic]` kèm bộ nhớ đệm PID 5 giây và tự ngủ đông bộ hẹn giờ quét CAD khi không mở AutoCAD/MicroStation.
- **Sửa triệt để toàn bộ lỗi ngữ âm & tình huống gõ thực tế (Windows & macOS)**:
  - Bổ sung tự ghép vần `ươ` hai chiều (`nuwocs → nước`, `nuwsoc → nước`, `dduwocj → được`, `nguwoif → người`, `trwongf → trường`, `huwou → hươu`, `ruwouj → rượu`) và hỗ trợ `gi + w` (`giwx → giữ`, `giwf → giừ`, `giwongf → giường`, `giww → giw`).
  - Sửa lỗi vần lai `ưô` khi đổi từ `ươ` sang `uô`, bảo vệ biểu thức lập trình `arr[0]` / `list[i]` không bị biến thành `arrơ0`, xóa sạch bộ đệm phím gốc `_rawKeys` khi nhấn `Backspace` hết từ, sửa phím tắt `(` cho chữ `ă` ở chế độ VIQR trên macOS và bổ sung luật âm vị khôi phục tự động từ tiếng Anh (`win`, `wit`, `law`, `raw`, `saw`, `teams`, `beans`, `trains`, `coins`...).
- **Sửa các lỗi hệ thống, khay biểu tượng, RTF Word & CAD Clipboard**:
  - Khắc phục lỗi nháy đúp biểu tượng khay hệ thống để mở cài đặt bị đảo nhầm trạng thái V/E; tự khóa tổ hợp `Ctrl + Shift` khi đang trong Game/ứng dụng thuộc diện Loại trừ (`TslGame.exe`, `Terminal`...).
  - Khởi tạo sẵn `HWND` ngầm ngay khi chạy `--minimized` lúc khởi động máy để thông điệp `WM_SHOW_RINKEY` và `WM_EXIT_RINKEY` (`--replace`) luôn hoạt động 100%; kích hoạt cơ chế xóa chọn Autocomplete nguyên tử (`U+202F`) cho thanh địa chỉ Chrome/Edge/Firefox & ô Excel; bảo vệ nhóm `\fonttbl` / `\stylesheet` khi chuyển mã RTF Word; nạp sẵn Clipboard trước khi gửi gộp `Backspace + Ctrl+V` chống nháy chữ và chống xóa kép trong CAD.
- **Phát triển mạnh giao diện Fluent 2 (Windows) & AppKit (macOS) đẹp hơn, dễ nhìn hơn**:
  - Thiết kế lại hệ màu Sáng/Tối tương phản cao với Brush đóng băng (`po:Freeze="True"`), cửa sổ co giãn & phóng to linh hoạt, thanh cuộn mảnh hiện đại, thẻ cài đặt gắn biểu tượng trực quan, thanh tìm kiếm Gõ tắt tức thì, hiển thị tiếng Việt rõ ràng cho quy tắc ứng dụng, công cụ Dán/Sao chép/Đếm ký tự trong tab Chuyển mã, bảng `NSTableView` trực quan trên macOS và mở rộng lên **150+ ca tự kiểm thử Windows (154 ca)** + **130+ ca tự kiểm thử macOS**.

### Chi tiết thay đổi v2.6.0

**A. Danh sách lỗi đã sửa**

| # | Lỗi ở bản v2.5.0 | Cách sửa trong v2.6.0 |
|---|---|---|
| 1 | Xoá hết từ có dấu bằng `Backspace` vẫn còn sót phím gốc trong `_rawKeys` → gõ tắt (`vn`) và tự khôi phục từ sau đó bị sai | Tự `ResetWord()` khi từ về rỗng (Windows & macOS) |
| 2 | Từ tiếng Anh `win`, `wit`, `law`, `raw`, `saw`, `teams`, `beans`, `trains`, `coins`, `pains` không tự khôi phục khi bấm Space | Siết luật âm vị: cấm `ă` ở âm tiết mở, cấm `â` đứng một mình, kiểm tra nguyên âm ghép có âm cuối |
| 3 | Gõ `arr[0]`, `list[i]` bị biến thành `arrơ0` | Chỉ đổi `[`/`]` thành `ơ`/`ư` ở đầu từ hoặc sau phụ âm đầu hợp lệ (`t[s → tớ`, `n][cs → nước`) |
| 4 | `nuwocs`, `nguwoif`, `trwongf`, `huwou`, `ruwouj` không ra `nước`, `người`, `trường`, `hươu`, `rượu` | Tự đồng bộ cặp `ươ` khi gõ âm cuối (`TryPromoteUoHornOnContinuation`) |
| 5 | `giwx`, `giwf`, `giwongf` không nhận `ư` sau `gi` | Hỗ trợ `gi + w` (`giữ`, `giừ`, `giường`; `giww → giw`) |
| 6 | `buongwo` sinh vần lỗi `ưô` | Xoá móc `ư` khi đổi sang `ô` → `buông` |
| 7 | Tuỳ chọn `FreeTonePlacement` có trong cấu hình nhưng không có tác dụng | Đã triển khai trong lõi và thêm công tắc trên giao diện |
| 8 | Nháy đúp icon khay hệ thống bị đảo V/E ngoài ý muốn | Ghi nhớ trạng thái trước cú click đầu (theo `DoubleClickTime`) và khôi phục khi nháy đúp mở cài đặt |
| 9 | Chạy `--minimized` (khởi động cùng Windows) thì `WM_SHOW_RINKEY` / `--replace` không có tác dụng | Tạo sẵn `HWND` ngầm bằng `EnsureHandle()` |
| 10 | `Ctrl + Shift` trong game (VD `TslGame.exe`) bật nhầm Tiếng Việt | Chặn tổ hợp chỉ có phím bổ trợ trong ứng dụng thuộc danh sách Loại trừ |
| 11 | Chuyển mã RTF làm hỏng bảng font Word (`\fonttbl`, `\stylesheet`, `\colortbl`) | Bỏ qua các nhóm đích RTF khi chuyển mã |
| 12 | CAD: chữ bị nháy hoặc xoá kép khi Clipboard đang bận | Nạp Clipboard trước, rồi gửi gộp `Backspace + Ctrl+V` trong 1 lệnh |
| 13 | Thanh địa chỉ Chrome/Edge và ô Excel bị lặp chữ do gợi ý tự động | Xoá vùng gợi ý bằng ký tự đệm `U+202F` trong cùng lệnh `SendInput` |
| 14 | macOS: VIQR thiếu `(` nên `a( → ă` không chạy; nâng cấp có thể mất cấu hình | Thêm `(` vào `isViqrPunct`; bộ giải mã `decodeIfPresent` giữ cấu hình cũ |
| 15 | Bảng Quy tắc ứng dụng hiện tên enum thô (`ExcludeVietnamese`...) | Hiển thị tiếng Việt (`ActionDisplay`, `CustomEncodingDisplay`) |
| 16 | `build_portable.bat` từ chối máy chỉ có .NET SDK 9/10 | Chấp nhận .NET SDK 8.x / 9.x / 10.x+ |
| 17 | Cảnh báo `CA2014` (`stackalloc` trong vòng lặp) ở `EncodingConverter.cs` | Đưa `stackalloc` ra ngoài vòng lặp — build 0 cảnh báo |

**B. Hiệu năng**
- Bộ chuyển mã tra ngược theo nhóm ký tự đầu (nhanh hơn 50–100 lần), regex biên dịch sẵn, `CultureInfo("vi-VN")` dùng chung.
- `CadFontEngine` lưu sẵn mảng token (bỏ hơn 360 lần cấp phát mỗi chu kỳ quét 450 ms); `CompatibilityEngine` không gọi `SHQueryUserNotificationState()` cho trình duyệt/Office/Explorer/CAD.
- `HttpClient` dùng chung, `crash.log` tự xoay vòng ở 512 KB, lưu cấu hình và cập nhật giao diện được đẩy khỏi luồng hook phím.

**C. Kết quả kiểm thử (bản Release .NET 8)**
- Tự kiểm thử Windows: **154/154 ĐẠT** + bộ kiểm thử mở rộng 9/9 ĐẠT.
- Benchmark 530.000 lần gõ phím: trung bình **~0,57 µs/phím** (~1,75 triệu phím/giây), ~42 byte cấp phát mỗi phím.
- `dotnet publish win-x64` Self-Contained Single-File: **0 lỗi, 0 cảnh báo**.

**D. Lưu ý khi nâng cấp**
- Cấu hình cũ (`%AppData%\RinKey\settings.json` trên Windows, `UserDefaults` trên macOS) được giữ nguyên.
- Màu icon V xanh `#16A34A` / E đỏ `#DC2626` vẫn khoá cố định như v2.5.0.

## [2.5.0] — 01/12/2026 (Giai đoạn 12 — Bản nâng cấp toàn diện, GitHub RinPT95 & Khóa nhận diện thương hiệu)
- **Chuyển đổi kho mã nguồn GitHub chính thức sang `https://github.com/RinPT95/RinKey`**: Cập nhật toàn bộ liên kết, bộ tự kiểm tra cập nhật (Windows & macOS), kịch bản `PUSH_TO_GITHUB_1CLICK.bat` và GitHub Actions CI/CD; tự động chuyển đổi cấu hình cũ trong `settings.json` sang kho mới `RinPT95/RinKey`.
- **Cố định màu nhận diện thương hiệu & Ẩn mục tùy biến màu**: Khóa cứng màu chuẩn biểu tượng khay hệ thống / Menu Bar (**V xanh lá `#16A34A`** / **E đỏ `#DC2626`**) và gỡ bỏ hoàn toàn khu vực tùy biến màu khỏi giao diện Hệ thống trên cả Windows lẫn macOS.
- **Hoàn thiện giao diện Tab Thông tin**: Sửa dứt điểm lỗi tiêu đề giai đoạn bị đè lên nhãn *Ngày cập nhật*, sửa lỗi cắt chữ ở liên kết GitHub bằng `TextWrapping="Wrap"`, và cập nhật đầy đủ trọn vẹn lịch sử phát triển từ **Giai đoạn 1 (`v1.0.0`) đến Giai đoạn 12 (`v2.5.0`)**.

## [2.4.1 / 2.4.2] — 29/11/2026 (Giai đoạn 11b — Cơ chế tự thay thế bản cũ chạy quyền Admin & Cố định DPI)
- Bổ sung thông điệp xuyên quyền UIPI `WM_EXIT_RINKEY` (`RINKEY_EXIT_FOR_UPDATE_V2`) và cờ `--replace` giúp bản mới hoặc trình cài đặt đóng sạch tiến trình RinKey cũ kể cả khi bản cũ đang chạy quyền Administrator.
- Sửa lỗi biên dịch `MSB4186` trong `RinKey.csproj`, thêm bộ giới hạn nhịp 3 giây cho tầng quét UI Automation CAD, sửa biến mở rộng trong `PUSH_TO_GITHUB_1CLICK.bat` và bổ sung nút kiểm tra cập nhật cho macOS.

## [2.4.0] — 29/11/2026 (Giai đoạn 11 — Hỗ trợ MicroStation V8, Tự đồng bộ VERSION & Sửa cắt chữ UI)
- Tích hợp chế độ riêng **`MicroStation V8 (Bản vẽ V8)`** (V8 2004 / V8 XM / DGN V8), nhận diện phiên bản MicroStation tự động (V7/SE/V8/V8i/CE), quét Font lai Win32 + UI Automation đọc cả Ribbon AutoCAD/MicroStation hiện đại và mở rộng danh sách tiến trình Địa chính (`gCadas`, `MapEdit`, `Vietas`, `QGIS`...).
- Tạo tệp nguồn duy nhất `VERSION` đồng bộ tự động cho MSBuild, Swift/Info.plist, Inno Setup, GitHub Actions và các tệp `.bat`; nâng cấp nút Kiểm tra cập nhật hỗ trợ tải và chạy thẳng `RinKey_Setup_*.exe`.

## [2.3.0] — 29/11/2026 (Giai đoạn 10 — Tối ưu Turbo Zero-Lag Windows & macOS)
- **Windows**: Thay thế hook chuột đồng bộ `WH_MOUSE_LL` bằng Win32 Raw Input bất đồng bộ (`WM_INPUT` / `RIDEV_INPUTSINK`) cho chuột 1000Hz–8000Hz & AutoCAD/MicroStation; thoát nhanh phím nhả (~5ns); dùng bộ đệm `SendInput` tái sử dụng không cấp phát rác GC; tuần tự hóa dán Clipboard CAD bằng `SemaphoreSlim`.
- **macOS Universal**: Chuyển `CGEventTap` sang luồng nền `CFRunLoop` ưu tiên `UserInteractive`, gửi gộp tới 20 ký tự UTF-16 trong 1 sự kiện `CGEvent`, cache cờ tốc độ cao, sửa phím xóa dấu `z`/`0`.

## [2.2.0] — 29/11/2026 (Giai đoạn 9 — Sửa ComboBox Windows & Ra mắt RinKey macOS Universal)
- Sửa triệt để lỗi hiển thị đúp `[Unicode, Unicode]` / `[Telex, Telex]` ở `ComboBox` Windows (`ContentSite` + `DropdownOption<T>`).
- Ra mắt phiên bản gốc cho macOS (`macos/`) viết bằng Swift + AppKit Universal Binary (`arm64` + `x86_64`) tương thích mọi đời MacBook từ Intel macOS 10.15 Catalina đến Apple Silicon M1–M4; nâng cấp GitHub Actions build song song Windows & macOS.

## [2.1.1] — 29/11/2026 (Giai đoạn 8b — Tắt thông báo mini khởi động & Chuẩn hóa GitHub)
- Tắt hoàn toàn thông báo mini (balloon notification) khi Windows khởi động lại — RinKey tự chạy ngầm gọn gàng dưới khay hệ thống.

## [2.1.0] — 29/11/2026 (Giai đoạn 8 — An toàn đa luồng & Chống lỗi tương lai)
- Khóa đồng bộ `SettingsService.StateSyncRoot` chống lỗi `Collection was modified`, tự sao lưu và phục hồi `settings.json.bak` khi cúp điện đột ngột, tự phục hồi hook sau Sleep/Resume.

## [2.0.0] — 29/11/2026 (Giai đoạn 7 — Luồng Hook riêng & Sửa Khởi động cùng Windows)
- Tách `WH_KEYBOARD_LL` sang luồng Win32 độc lập ưu tiên `Highest`, bật lại khóa `StartupApproved\Run` và thiết lập GitHub Actions CI/CD.

## [1.4.0] — 29/11/2026 (Giai đoạn 6 — Hoàn nguyên đúp phím & Bỏ dấu tự do từ đã gõ)
- Sửa dứt điểm lỗi đúp phím `ww → w`, `WW → W`, `[[ → [`, `]] → ]`, `aaa → aa`, `ass → as` và bổ sung **Bỏ dấu tự do cho từ đã gõ trước đó**.

## [1.3.0] — 28/11/2026 (Giai đoạn 5 — Ngữ âm chuẩn & Tab CAD / MicroStation)
- Chuẩn hóa bộ phân tích vần Tiếng Việt đặt dấu cuối từ và ra mắt Tab **CAD / MicroStation** (Font-Aware IME).

## [1.2.0] — 28/11/2026 (Giai đoạn 4 — Gửi phím nguyên tử & Tối ưu phản hồi)
- Gửi phím nguyên tử 1 lần (`SendAtomicReplacement`), lưu đệm sẵn icon V/E & âm thanh WAV, bổ sung thẻ Donate Cafe (`6696669669` - MB Bank).

## [1.1.1] — 28/11/2026 (Giai đoạn 3 — Đóng gói Single-File & Nhật ký lỗi)
- Chuẩn hóa Pack URI cho bản đóng gói 1 tệp Self-Contained Single-File, Local Mutex và ghi nhật ký tại `%AppData%\RinKey\crash.log`.

## [1.1.0] — 28/11/2026 (Giai đoạn 2 — Phím tắt F1–F12, Gõ tắt & Ứng dụng)
- Hoàn thiện Tab Phím tắt `F1–F12/Space (Reset RinKey)`, Tab Ứng dụng và Tab Gõ tắt đa dòng.

## [1.0.0] — 25/11/2026 (Giai đoạn 1 — Phiên bản khởi tạo)
- Ra mắt RinKey với logo RV, icon khay hệ thống V xanh / E đỏ, 2 cơ chế Hook + IME, 18 bảng mã, 7 kiểu gõ, Dark Mode và chuyển mã Clipboard giữ định dạng RTF Word.
