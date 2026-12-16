# Lịch sử cập nhật RinKey (Theo thứ tự từ cũ tới mới: v1.0.0 → v2.9.0)

| Phiên bản | Ngày | Hạng mục cập nhật chính |
| :--- | :--- | :--- |
| **v1.0.0** | 25/11/2026 | Phiên bản khởi tạo RinKey cho Windows: Hỗ trợ Telex, VNI, VIQR, 18 bảng mã Tiếng Việt, khay hệ thống V/E và giao diện Sáng / Tối (Dark Mode). |
| **v1.1.0** | 28/11/2026 | Bổ sung bộ phím tắt chức năng nhanh `F1–F12`, bảng gõ tắt đa dòng tự khớp chữ HOA/thường và quy tắc riêng theo từng ứng dụng (`.exe`). |
| **v1.2.0** | 28/11/2026 | Nâng cấp cơ chế gửi phím nguyên tử `SendInput` 1 lần chống nuốt ký tự và bổ sung thông tin tác giả & mục Donate ủng hộ. |
| **v1.3.0** | 28/11/2026 | Chuẩn hóa ngữ âm đặt dấu tự do ở cuối từ (`ươ`, `gi+w`, `qu/gi`) và ra mắt Tab chuyên dụng CAD / MicroStation (`V7/SE/V8i/CE`). |
| **v1.4.0** | 29/11/2026 | Hoàn nguyên phím đúp thông minh (`ww → w`, `aa → a`, `ss → s`, `[[ → [`) & bỏ dấu tự do cho từ đã gõ trước đó khi lùi con trỏ. |
| **v2.0.0** | 29/11/2026 | Tách luồng `WH_KEYBOARD_LL` ưu tiên cao độc lập khỏi UI, tự khởi động cùng Windows không hỏi UAC (Task Scheduler) & tích hợp GitHub Actions CI/CD. |
| **v2.1.0** | 29/11/2026 | Gia cố an toàn đa luồng lock-free cho bảng gõ tắt `O(1)`, tự phục hồi Hook sau chế độ Sleep/Hibernate & khởi động âm thầm `--minimized`. |
| **v2.2.0** | 29/11/2026 | Tối ưu tương phản giao diện ComboBox/DataGrid ở chế độ Tối & ra mắt bản macOS Universal (Intel & Apple Silicon `M1–M4`). |
| **v2.3.0** | 29/11/2026 | Tối ưu tốc độ gõ Turbo: Thay `WH_MOUSE_LL` bằng Win32 Raw Input chuột bất đồng bộ `0ms` & luồng macOS `CFRunLoop` độc lập. |
| **v2.4.0** | 29/11/2026 | Mở rộng hỗ trợ bản vẽ MicroStation V8, tự đồng bộ tệp nguồn `VERSION` duy nhất & cơ chế nâng cấp trình cài đặt Admin-Safe. |
| **v2.5.0** | 01/12/2026 | Đồng bộ kho GitHub chính thức `RinPT95/RinKey`, chuẩn hóa nhận diện thương hiệu & tối ưu thanh địa chỉ Chrome / Edge / Excel. |
| **v2.6.0** | 04/12/2026 | Hoàn thiện giao diện Fluent 2 Hiện đại & Gọn nhẹ (Compact), cửa sổ nổi IME Composition và tự khôi phục từ tiếng Anh thông minh. |
| **v2.7.0** | 05/12/2026 | Bổ sung khôi phục dấu `E → V`, từ điển 201 cụm từ hay sai, Quản lý Font & Google Fonts, Gõ tắt từ xa, bảo vệ ô mật khẩu, Office COM & hỗ trợ Windows 64-bit / 32-bit. |
| **v2.8.0** | 06/12/2026 | Nâng cấp hiệu năng lõi, tách phím Móc/Trăng Custom, khôi phục `E → V` `Alt+Z`, chuyển mã RTF trộn nhiều bảng mã & xác minh kép Google Fonts. |
| **v2.8.1** | 06/12/2026 | Thu gọn bảng khay hệ thống dạng Flyout Menu bật ngang (`Cascading Submenu`) & tự động dọn rác bản cũ trên ổ đĩa C. |
| **v2.8.2** | 07/12/2026 | Bản vá ổn định gõ Tiếng Việt liên tục trên trình duyệt & ứng dụng (`Hotfix`). |
| **v2.8.3** | 08/12/2026 | Kiến trúc giao diện 2026 Bento 3D Glassmorphism, Logo `RV` mới, đồng bộ 3 bề mặt & sửa dứt điểm nhận diện phím trên Chrome / đa ứng dụng. |
| **v2.8.4** | 11/12/2026 | Gõ tự do viết tắt có `Đ` (QĐ, BĐS, HĐND) khi gõ nhanh, nhận diện tiếng Việt ngay phím đầu tiên trên Chrome / mọi ứng dụng & hiệu ứng thu phóng cửa sổ. |
| **v2.8.5** | 14/12/2026 | Sửa triệt để lỗi nhảy tên liên hệ vào ô chat Zalo / Messenger, tăng tốc nhận diện Tiếng Việt `0ms` khi chuyển app/tab/test web, tự nhận diện Font bản vẽ CAD (`.dwg`/`.dxf`/`.dgn`) & tự động đề xuất tải/cài Font CAD còn thiếu, bỏ hộp thoại *Select Setup Install Mode* & tích hợp ký số Authenticode. |
| **v2.8.6** | 14/12/2026 | Sửa triệt để lỗi cú pháp PowerShell 5.1 (`The term 'if' is not recognized`) trong `scripts/ensure_prerequisites.ps1`, chuẩn hóa toàn bộ script `.bat`/`.ps1` chạy an toàn trong thư mục chứa dấu tiếng Việt & dấu ngoặc ` (1)`, thiết lập cổng khóa hồi quy tự động (`scripts/verify_scripts_and_locks.py` & `docs/REGRESSION_LOCK_POLICY.md`). |
| **v2.8.7** | 15/12/2026 | Sửa triệt để vĩnh viễn lỗi cập nhật phần mềm (`System.Net.Quic` / `PublishTrimmed`), rà soát & triệt tiêu toàn bộ 23 lỗi tồn đọng trên Windows UI, Services, Lifecycle, Bootstrapper, Inno Setup & macOS Swift, khóa chống hồi quy tự động (`461/461 PASS`) & đóng gói chuẩn dưới 20 MB. |
| **v2.9.0** | 16/12/2026 | **Nâng cấp toàn diện giao diện sang ngôn ngữ thiết kế Liquid Glass UI (Optical Refractive Glass UI) trên Windows & macOS: hệ vật liệu kính mờ đa tầng, viền khúc xạ Specular Rim 45° + phản quang nội viền 1px, hình học bo góc đồng tâm Concentric Squircle & xoá nền trong suốt 100%, thanh công cụ nổi Floating Glass Capsules, đồng bộ 26 icon vector kính bán trong suốt Duo-Tone, Logo RV quang học mới, chuyển động đàn hồi `cubic-bezier(0.22, 1, 0.36, 1)` mượt nhạy tức thì, bảo toàn 100% tính năng & đóng gói dưới 20 MB.** |

---

## Chi tiết cập nhật phiên bản mới nhất — v2.9.0 (16/12/2026)

1. **Hệ vật liệu quang học Liquid Glass UI & Bo góc xoá nền sạch 100%**:
   - Thiết lập hệ thống Design Tokens tập trung đóng băng GPU (`po:Freeze="True"`) cho cả chế độ **Tối (Dark)** và **Sáng (Light)**: tầng nền Caustic Ambient Mesh (`GlassAmbientGlowTopLeftBrush`, `GlassAmbientGlowBottomRightBrush`), tầng Panel kính chính (`SurfaceBrush`, `CardBrush`), tầng nổi mật độ cao chống chữ đè chữ (`PopoverGlassBrush`), viền khúc xạ ánh sáng 45° (`WindowRimBorderBrush`, `CardRimBorderBrush`, `PopupRimBorderBrush`, `ActivePillRimBrush`) và dải phản quang nội viền 1px (`GlassInnerSheenBrush`).
   - Toàn bộ 10 cửa sổ giao diện Windows (`MainWindow`, `TrayPopupWindow`, `TrayContextMenuWindow`, `CadFontPromptWindow`, `PhraseDictionaryWindow`, `RemoteShortcutWindow`, `RestoreConfirmWindow`, `TargetPickerWindow`, `CompositionWindow`, `SpellOverlayWindow`) chuyển sang khung kính không viền thô (`WindowStyle="None" AllowsTransparency="True" Background="Transparent"`), bo góc đồng tâm `R_outer = R_inner + Padding` (`20px → 16px → 11px → 8px`) và khử sạch hoàn toàn hộp nền vuông ở 4 góc.
2. **Thanh công cụ nổi (Floating Glass Capsules), Fluid Active Pill & Menu kính mật độ cao**:
   - Tái cấu trúc Thanh tiêu đề, Thanh lệnh nhanh (Top Command Capsule) và Thanh điều hướng trái (Floating Sidebar Dock) thành các viên nang kính nổi tách mép `12px`, phân nhóm chức năng bằng vạch chia kính mảnh `1px` (`GlassClusterDivider`).
   - Nút đang kích hoạt được bao bọc bởi viên nang kính phát sáng (`ActiveGlassPillBrush` / `AccentPillBrush` + `ActivePillRimBrush`), hiệu ứng lún xúc giác `scale(0.96)` khi nhấn và menu thả xuống / Context Menu dùng vật liệu `PopoverGlassBrush` kèm bóng đổ môi trường mềm (`PopoverAmbientShadow`).
3. **Đồng bộ 100% Hệ thống 26 Icon Vector Liquid Glass & Logo RV Quang học mới**:
   - Thiết kế mới hoàn toàn **Logo RV Liquid Glass** siêu phân giải `2048×2048` (bo góc superellipse squircle mượt mà, vòm kính phản quang 3D, mũ Tiếng Việt `^` sắc nét, xoá nền ngoài trong suốt tuyệt đối `rgba(0,0,0,0)`) đồng bộ trên `.png`, `.ico`, `.icns`, `.svg` và biểu tượng khay hệ thống V/E động (`IconGeneratorService.cs` & macOS `SystemMacService.swift`).
   - Chuẩn hóa toàn bộ 26 icon vector trong `Icons3D.xaml` theo nét bo tròn đồng nhất `1.65px` (`Round` caps/joins), chất liệu kính 2 lớp bán trong suốt (`Duo-Tone Translucent Glass`) và tự động giảm `Opacity 0.38` khi `Disabled`.
4. **Chuyển động đàn hồi Fluid Spring Physics & Tối ưu hiệu năng GPU**:
   - Nâng cấp `WindowZoomAnimator.cs` và công tắc `FluentToggleSwitch` sang đường cong đàn hồi chuẩn **`KeySpline="0.22,1,0.36,1"`** (`165ms–185ms`), bổ sung chuyển động trượt/mờ nhẹ trên GPU khi chuyển Tab và giữ 0 hiệu ứng blur/shadow lồng nhau trên danh sách cuộn để giao diện phản hồi tức thì `0ms`.
   - Bảo toàn tuyệt đối **100% tính năng, sự kiện, ID điều khiển, phím tắt và toàn bộ khóa chống hồi quy** từ `v1.0.0` → `v2.9.0`.

---

## Chi tiết cập nhật v2.8.7 (15/12/2026)

1. **Khắc phục triệt để vĩnh viễn lỗi không kiểm tra / không cập nhật được phần mềm**:
   - Bật `<Http3Support>false</Http3Support>` trong `RinKey.csproj`, `build_portable.bat`, `.github/workflows/build-release.yml` và ngừng xóa `System.Net.Quic.dll`, loại bỏ hoàn toàn ngoại lệ `FileNotFoundException: System.Net.Quic` & `TypeLoadException: System.IAsyncDisposable` trong bản phát hành nén `PublishTrimmed`.
   - Nâng cấp `SystemService.cs` sang cơ chế cập nhật 2 kênh bền vững (**GitHub Releases API** → tự động dự phòng sang **GitHub Web Redirect** không bị giới hạn 60 req/giờ), tải tệp `.part` nguyên tử, xác minh `SHA-256` chuẩn theo đúng tên tệp và bắt an toàn lỗi khóa tệp `.exe` đang chạy.
2. **Triệt tiêu toàn diện 23 lỗi tồn đọng qua rà soát 3 mũi (Windows C#/WPF, Win32 C++, Inno Setup & macOS Swift)**:
   - **Giao diện WPF & Chống treo phím**: Tự hủy trạng thái bắt phím nóng (`CancelHotkeyCapture`) khi đổi tab / thu nhỏ / đóng / mất tiêu điểm; đồng bộ lại UI khi chuyển chế độ Hiện đại ↔ Cổ điển; bảo vệ 100% trình xử lý `async void` bằng `try/catch/finally` (Dashboard, Khay hệ thống, Hộp thoại Font CAD) để không bao giờ văng ứng dụng.
   - **Services & CAD Font**: Chống ghi đè cấu hình cũ trên `SettingsService` bằng bộ đếm tuần tự đơn điệu (`_serializeSeq`/`_lastWrittenSeq`); mở rộng bộ đọc ngữ cảnh `CaretWordReader` lên 64 ký tự (chống cắt hụt khi gặp CRLF/emoji); sửa triệt để lỗi bỏ qua `FileScanCache` trên file DWG lớn và chuẩn hóa so khớp tên tệp chính xác (`Path.GetFileName`); bỏ qua font đã cài trong `CadFontPackService` + tải cache nguyên tử `.part`; kiểm tra trùng byte trước khi ghi đè trong `FontManagerService` (tránh mất font đang sử dụng); xác minh thật `DoesScheduledTaskExist()` khi gỡ/chuyển chế độ khởi động cùng Windows.
   - **Vòng đời App, Bootstrapper & Bộ cài Windows**: Đóng sạch `Process` và IPC `WaitHandle`/`CancellationTokenSource` khi thoát; `RinKey_Portable_2.8.7.exe` kiểm tra dấu phiên bản `.rinkey_version` (không chạy nhầm bản cũ đã giải nén) và chỉ chạy lõi phụ thuộc `.NET 8` khi máy thực sự có runtime; `RinKey_Setup.iss` dọn sạch tác vụ `RinKey_AutoStart_Elevated` khi gỡ cài đặt và nhận diện đúng khóa `WOW6432Node` của `.NET 8 Desktop Runtime`.
   - **macOS Swift**: Bảo vệ đồng bộ luồng cho `RinSettingsStore` (`snapshot()`/`update(_:)` + `saveQueue`), kiểm tra `CFGetTypeID` chống ép kiểu lỗi trên Accessibility `AXUIElement`/`AXValue`, dùng đồng hồ đơn điệu `uptimeNanoseconds` chống tràn số `UInt64`, chống ghi đè `tapThread` khi khởi động lại và đảm bảo thứ tự FIFO khi mở rộng gõ tắt kèm dấu câu.
3. **Khóa tự động toàn bộ tính năng hoàn chỉnh & Lịch sử cập nhật đầy đủ 21 phiên bản**:
   - Nâng cấp `scripts/verify_scripts_and_locks.py` với 13 khóa kiểm toán mới + 4 ca tự kiểm thử mới trong `SelfTestRunner.cs` (**461/461 PASS**).
   - Hiển thị trọn bộ lịch sử cập nhật chi tiết đủ **21 phiên bản (`v1.0.0` → `v2.8.7`)** ngay trong Tab Thông tin trên cả Windows (WPF) và macOS.

---

## Chi tiết cập nhật v2.8.6 (14/12/2026)

1. **Sửa triệt để lỗi PowerShell 5.1 trên máy mới**:
   - Loại bỏ hoàn toàn cú pháp nội tuyến `(if ...)` gây lỗi `The term 'if' is not recognized` trong `scripts/ensure_prerequisites.ps1` trên Windows PowerShell 5.1.
2. **Chuẩn hóa toàn bộ script `.bat` / `.ps1` chạy an toàn trên đường dẫn Tiếng Việt & dấu ngoặc**:
   - Chuyển toàn bộ script sang thuần ASCII + CRLF, sử dụng đường dẫn tương đối sau `pushd "%~dp0"` và đọc `VERSION` bằng `for /f tokens=1` để chạy ổn định trong thư mục có dấu (`phần mềm`), khoảng trắng và dấu ngoặc ` (1)`.
3. **Thiết lập hệ thống khóa hồi quy tự động**:
   - Khởi tạo `scripts/verify_scripts_and_locks.py` (kiểm tra AST PowerShell thực tế, `-VerifyOnly`, an toàn Batch, khóa Inno Setup BOM/CRLF & nhất quán phiên bản trên 21 mốc) cùng `docs/REGRESSION_LOCK_POLICY.md`.

---

## Chi tiết cập nhật v2.8.5 (14/12/2026)

1. **Khắc phục triệt để lỗi tự sao chép / nhảy tên liên hệ vào ô chat trong Zalo, Messenger & ứng dụng nhắn tin**:
   - Nguyên nhân gốc: khi bấm chuột chọn một cuộc hội thoại mới trong Zalo (Electron) hoặc Messenger (WebView2/UWP) hoặc chat trên trình duyệt, `CaretWordReader` chạy truy vấn UI Automation (`TextPatternRange.MoveEndpointByUnit`) sau 55ms; trên cây DOM `contenteditable` đang rỗng, con trỏ UIA lùi vượt qua ranh giới khung nhập tin nhắn lên tiêu đề tên người chat phía trên, nạp tên liên hệ vào `_pendingRehydratedWord` và chèn thẳng vào ô chat ở phím gõ đầu tiên.
   - Giải pháp 5 lớp: tắt hoàn toàn UIA Caret Probe chéo tiến trình trên toàn bộ ứng dụng Chat/Electron/WebView2/Trình duyệt (`Zalo`, `Messenger`, `Facebook`, `WhatsApp`, `Telegram`, `Discord`, `Teams`, `Chrome`, `Edge`, `Firefox`... — cả bản Windows và macOS) trong khi vẫn giữ bộ nhớ lịch sử từ `_wordHistory` 0ms khi nhấn Backspace; bổ sung khóa chặt `ControlType.Edit`/`Document`, chặn ô rỗng, chặn vượt `DocumentRange`, đối chiếu `ValuePattern` và kiểm tra khớp `focusHwnd`.
2. **Tăng tốc độ tự nhận diện Tiếng Việt lên mức tức thì (`0ms`) khi chuyển ứng dụng, chuyển tab, đổi cuộc hội thoại & test gõ trên web**:
   - Loại bỏ ngưỡng trễ 80ms khi kiểm tra cửa sổ đích và chặn hiện tượng sự kiện `EVENT_SYSTEM_FOREGROUND` đến trễ xóa mất ký tự đầu tiên vừa gõ nhanh sau khi `Alt+Tab` hoặc nhấp chuột chuyển cửa sổ.
   - Bổ sung bộ đệm ánh xạ nhanh `HwndExeCache` (giải quyết tức thì tiến trình UWP bên trong `ApplicationFrameHost.exe` như Messenger/WhatsApp mà không cần duyệt lại cây cửa sổ con) và đọc tiêu đề cửa sổ không chặn.
   - Phân tách thông minh giữa **Thanh địa chỉ trình duyệt (Omnibox)** và **Nội dung trang web** (Zalo Web, Messenger Web, 10FastFingers, Monkeytype...): chỉ chèn ký tự xóa gợi ý URL `U+02C7` khi con trỏ thực sự ở thanh địa chỉ hoặc ô bảng tính, giúp gõ trên trang test tốc độ web và ô chat mượt tuyệt đối, không bao giờ phát sinh ký tự phụ.
3. **Nâng cấp toàn diện nhận diện Font bản vẽ CAD (`.dwg` / `.dxf` / `.dgn`), đồng bộ Tiếng Việt & Tự động đề xuất tải / cài đặt Font CAD còn thiếu**:
   - Tích hợp bộ phân tích trực tiếp tệp bản vẽ **`.dwg` (`AC1012`–`AC1032`, giải nén LZ77 AutoCAD 2004–2026 & quét luồng bit dịch MSB `0..7` cho cả ASCII và UTF-16LE)**, **`.dxf`**, **`.dgn`** kết hợp đọc COM `ActiveDocument.TextStyles` & `GetFont(TypeFace)`.
   - Sửa lỗi cắt mất tên font bắt đầu bằng dấu chấm (`.VnTime`, `.VnArial`...) và mở rộng nhận diện toàn bộ tên tệp font 8.3 DOS VNI (`vtimesn.ttf`, `VHELVEN.TTF`, `VAVON.TTF`, `1vni.shx`...), TCVN3 (`VHTIME.TTF`, `VHHELS.TTF`, `PECC3Vn.shx`, `ABCROM.SHX`...) và Bách Khoa HCM (`BK_HCM1*`).
   - Tự động đồng bộ bảng mã Tiếng Việt (`TCVN3` / `VNI` / `Unicode`) khớp với bản vẽ đang mở; khi phát hiện bản vẽ dùng font mới chưa có trên máy, tự động bật hộp thoại đề xuất tải gói **350 Font CAD Tiếng Việt chuẩn** (xác minh `SHA-256`) và tự động cài đặt font `.TTF` vào Windows Fonts (đọc chuẩn bảng `name` TrueType) đồng thời chép font `.SHX` vào tất cả thư mục `Support` của AutoCAD / ZWCAD / GstarCAD / BricsCAD.
4. **Gia cố GitHub Actions CI/CD**:
   - Tách luồng `build-macos` sang pool `macos-15-intel` kèm `build-macos-fallback` và cấu hình `publish-release` luôn phát hành trọn vẹn bộ cài Windows ngay cả khi máy chủ macOS của GitHub quá tải tạm thời.

---

## Chi tiết cập nhật v2.8.4 (11/12/2026)

1. **Gõ tự do chữ viết tắt có `Đ` — sửa lỗi `QĐ` thành `QDD` khi gõ nhanh**:
   - Nguyên nhân gốc: lõi cũ chỉ đổi `dd → đ` khi chữ `d` đứng **đầu từ**, nên `QDD`, `BDDS`, `HDDND` bị giữ nguyên; đồng thời từ không có nguyên âm bị coi là sai chính tả và tự khôi phục về phím thô.
   - Nay `dd` ngay sau phụ âm được đổi thành `đ` ở bất kỳ vị trí nào: `QDD → QĐ`, `qdd → qđ`, `QdD → QĐ`, `BDDS → BĐS`, `HDDND → HĐND`, `PGDD → PGĐ`, VNI `qd9 → qđ`; gõ thêm một `d` để sửa lại (`QDDD → QDD`). Các từ tiếng Anh như `add`, `odd`, `reddit`, `hidden` vẫn giữ nguyên.
   - Chữ viết tắt có `Đ` được công nhận hợp lệ nên không bị tự khôi phục khi nhấn Space (đồng bộ cả bản Windows và macOS).
2. **Nhận diện tiếng Việt ngay phím đầu tiên trên Chrome & mọi ứng dụng**:
   - Làm nóng trước (JIT warm-up) toàn bộ lõi gõ, bảng mã, từ điển, gõ tắt **trước khi** cài Hook bàn phím nên phím đầu tiên không còn bị Windows bỏ qua do quá thời gian chờ Hook.
   - Bỏ biên dịch Regex lúc chạy gây khựng ở phím đầu; đọc tiêu đề cửa sổ không chặn (`InternalGetWindowText`); nhận diện trình duyệt theo lớp cửa sổ khi chưa đọc được tên tiến trình (Chrome lúc vừa khởi động); không gọi UI Automation chéo tiến trình trên trình duyệt.
   - Khi tự khôi phục từ sai chính tả / gõ tắt bằng Space, Tab, Enter hoặc dấu câu: phím ranh giới được gửi lại **cùng một lô nguyên tử** với phần thay thế nên không còn bị đảo thứ tự / nuốt chữ khi gõ nhanh.
3. **Giao diện**:
   - Thẻ trạng thái bên trái: bỏ dòng thông số kỹ thuật, căn giữa, tên ứng dụng tự xuống dòng thay vì bị khuất (đủ chỗ cho dấu chồng như `Ứ`).
   - Thanh tiêu đề: chữ `RinKey` và dòng phiên bản dùng chung đường cơ sở, căn giữa theo chiều dọc.
   - Thêm hiệu ứng phóng to khi mở / thu nhỏ khi đóng, ẩn xuống khay, thu nhỏ cửa sổ (Dashboard, Mini Flyout, Menu khay).
   - Phóng to cửa sổ (Maximize) luôn vừa khít vùng làm việc của màn hình, không bị che bởi thanh tác vụ.
   - Thông tin: bỏ chữ `Open Source` / `mã nguồn mở`, thông tin bản quyền rút gọn thành `Copyright © Tiến Phạm`.
4. **Gia cố sau review chéo độc lập**:
   - `đ` chỉ được tạo khi **chưa có nguyên âm đứng trước** chữ `d` (đ luôn đứng đầu âm tiết) — áp dụng cho cả Telex và VNI `9`, nên `Model9`, `iPad9`, `wedding`, `padding` không bao giờ bị biến thành `đ`.
   - Phím Space / Tab / Enter được gửi lại giữ nguyên **Shift** (Shift+Enter xuống dòng trong Zalo/Messenger không bị gửi tin), **scan code** và cờ **phím mở rộng** (Numpad Enter, `KeyboardEvent.code` trên web, game Raw Input) — kể cả ở chế độ dán Clipboard.
   - Chỉ nhận diện trình duyệt theo lớp cửa sổ khi **chưa đọc được tên tiến trình**; Spotify, Postman, Teams, ứng dụng CEF/WebView2 giữ đúng chiến lược riêng. UI Automation chỉ tạm bỏ qua 2,5 giây đầu khi trình duyệt vừa nhận focus nên tính năng bỏ dấu lùi vẫn hoạt động trên Chrome/Edge/Firefox.
   - Hiệu ứng phóng to / thu nhỏ của cửa sổ chính làm mờ **cả khung cửa sổ** (layered alpha tạm thời) thay vì để lại khung trống.
   - Làm nóng trước cả các hàm Win32 (`SendInput`, `MapVirtualKey`, `GetAsyncKeyState`…); ô Edit cổ điển không nạp nhầm đuôi URL (`google.com`); phóng to cửa sổ chừa 1px cho thanh tác vụ tự ẩn và không tràn màn hình nhỏ DPI cao.

---

## Chi tiết cập nhật v2.8.3 (08/12/2026)

1. **Kiến trúc giao diện 2026 Bento 3D Glassmorphism & Logo `RV` mới**:
   - Thiết kế lại toàn bộ hệ thống màu sắc 4 lớp **Deep Slate (`#0B0F17`, `#131924`, `#1A2230`, `#232D3F`)** kết hợp **Adaptive Light Mode (`#F8FAFC` / `#FFFFFF`)** đạt chuẩn tương phản chống chói **WCAG 2.1 AA** và hiệu ứng viền sáng **1px Rim Lighting**.
   - Thay mới hoàn toàn bộ nhận diện thương hiệu với **Logo `RV` 3D Glassmorphism** sắc nét trên cả Windows (`.ico`, `.png`, `.svg`) và macOS (`AppIcon.icns`) cùng bộ **16 biểu tượng vector 3D Glassmorphism `po:Freeze="True"`** tốn 0 byte cấp phát lúc chạy.
   - Chuyển cấu trúc thanh điều hướng bên trái sang `<Grid>` 2 hàng co giãn thông minh để thẻ **`Ứng dụng: RinKey`** luôn hiển thị trọn vẹn, không bao giờ bị khuất khi thu nhỏ (`780x550`), phóng to hay ở màn hình DPI `125%–200%`.
2. **Đồng bộ 3 bề mặt tương tác & Tinh gọn thuật ngữ (`Vie / Eng`)**:
   - Đồng bộ thống nhất 3 bề mặt: **Dashboard mở rộng**, **Mini Flyout** (Click chuột trái vào khay hệ thống) và **Custom Glassmorphic Context Menu** (Click chuột phải vào khay hệ thống, tự động lật menu con thông minh khi sát mép màn hình đa màn hình High-DPI; bấm chuột giữa chuyển nhanh `Vie ↔ Eng`).
   - Tinh gọn nhãn chế độ thành **`V · Vie` / `E · Eng`**, rút gọn mục **`Cập nhật phần mềm`**, ẩn các nhãn kỹ thuật rườm rà trên giao diện (nhưng vẫn giữ 100% tính năng chạy nền gồm lõi tốc độ cao, khởi động âm thầm `--minimized` và xác minh kép `SHA-256` + `OFL` khi tải Google Fonts) và cô đọng bảng **Lịch sử cập nhật** theo 5 giai đoạn súc tích.
3. **Sửa dứt điểm lỗi nhận diện phím ban đầu trên Chrome & Đồng bộ `Vie / Eng` tức thì trên mọi ứng dụng**:
   - Bổ sung cơ chế đồng bộ cửa sổ tiền cảnh tức thì `SyncForegroundWindowFast` (`O(1)`, `< 0.03ms`) ngay khi khởi động, chuyển cửa sổ (`EVENT_SYSTEM_FOREGROUND` & `EVENT_SYSTEM_MINIMIZEEND`), nhấp chuột hoặc gõ phím đầu tiên.
   - Hỗ trợ song song cả **`Ctrl + Shift`** (chuyển nhanh `Vie ↔ Eng`) và **`Alt + Z`** (khôi phục dấu `E → V` & chuyển chế độ).
   - Thay thế ký tự khoảng trắng sentinel `U+202F` bằng ký tự bổ trợ `U+02C7` trong `SendAtomicReplacement` để các ô nhập Email/Tìm kiếm/React trên Chrome không bao giờ cắt khoảng trắng làm nuốt chữ, đồng thời loại bỏ chu kỳ cài lại Hook định kỳ 4s/12s gây khựng vi mô.

---

## Chi tiết cập nhật phiên bản v2.8.2 (07/12/2026)

1. **Khắc phục lỗi tự mất Tiếng Việt khi bật `Nhớ theo App` (`AutoRememberPerAppState`)**:
   - Khi người dùng nhấp chuột trái/phải vào biểu tượng khay hệ thống (`Shell_TrayWnd`) hoặc mở bảng bật lên `TrayPopupWindow` / `MainWindow` (`RinKey.exe`) để bật lại `V · Tiếng Việt`, phiên bản trước ghi trạng thái vào `RinKey.exe` / `explorer.exe` thay vì ứng dụng đang gõ, khiến ngay khi quay lại trình duyệt (Opera Neon, Chrome, Edge, Word...) bộ gõ tự động lật ngược về chế độ `E` dù khay hệ thống vẫn báo `● V`. Bản `v2.8.2` ánh xạ chính xác sang tiến trình làm việc gần nhất (`_lastUserAppProcessName`) và giữ nguyên trạng thái thực tế.
2. **Nhận diện đầy đủ cửa sổ trình duyệt mới (`Opera Neon`, `Chromium`, `Firefox`) & Thoát toàn màn hình YouTube mượt mà**:
   - Mở rộng nhận diện theo lớp cửa sổ Win32 (`Chrome_WidgetWin_*`, `MozillaWindowClass`) và danh sách trình duyệt (`neon.exe`, `opera_gx.exe`, `comet.exe`, `centbrowser.exe`, `thorium.exe`...) để chế độ Game toàn màn hình không bao giờ nhận nhầm khi xem video YouTube toàn màn hình, đồng thời tự kiểm tra lại trạng thái cửa sổ thực tế để mở khóa phím ngay khi thoát toàn màn hình trong cùng một cửa sổ.
3. **Cơ chế tự phục hồi Hook bàn phím ngầm (`Self-Healing WH_KEYBOARD_LL Watchdog`) & Loại bỏ kẹt lặp phím**:
   - Tách hoàn toàn thông báo ẩn gạch chân chính tả (`SpellOverlayUpdated`) ra khỏi luồng `WH_KEYBOARD_LL` (tránh mọi nguy cơ `LowLevelHooksTimeout` của Windows), kết hợp bộ canh gác tự động làm mới `WH_KEYBOARD_LL` khi nhấp chuột/đổi cửa sổ sau thời gian nghỉ hoặc mở khóa máy (`SessionUnlock`), và gỡ bỏ bộ lọc lặp phím gây đứt dấu Telex (`ee → ê`) khi mất sự kiện nhả phím.

---

## Chi tiết cập nhật phiên bản v2.8.1 (06/12/2026)

1. **Menu khay hệ thống phân tầng bật ngang siêu gọn (`Cascading Flyout Submenu`)**:
   - Thu gọn danh sách 10 mục tác vụ dọc dưới khay hệ thống thành **3 nhóm Menu con bật ngang** (*Công cụ văn bản, Font & CAD* · *Gõ tắt & Từ điển 201 cụm từ* · *Hệ thống, Giao diện & Dọn ổ C*), giảm gần 40% chiều cao bảng điều khiển nhanh.
   - Tự động tính toán không gian màn hình để mở bảng con sang **bên trái** hoặc **bên phải** mượt mà, gắn cờ `WS_EX_NOACTIVATE` để bấm chọn hoặc bật/tắt ngay bên trong menu con không làm mất tiêu điểm cửa sổ chính.
2. **Tự động dọn bộ nhớ đệm bản cũ trên ổ đĩa C (`%TEMP%\.net\RinKey`)**:
   - Giải quyết triệt để hiện tượng mỗi lần chạy thử/cập nhật bản Portable Single-File mới làm phát sinh thêm thư mục giải nén ~145 MB trong `%TEMP%\.net\RinKey\<BundleHash>`: RinKey tự động quét ngầm sau khi khởi động 5 giây (bảo vệ tuyệt đối thư mục của tiến trình đang chạy) và bổ sung nút **🧹 Dọn rác bản cũ trên ổ C (.NET Temp)** ngay trong menu khay hệ thống để kiểm tra & giải phóng dung lượng tức thì.

---

## Chi tiết cập nhật phiên bản v2.8.0 (06/12/2026)

1. **Gõ tiếng Việt linh hoạt & Tự định nghĩa tách biệt hoàn toàn**:
   - Tách riêng phím **Dấu móc (`ơ ư`)** và **Dấu trăng (`ă`)** trong kiểu gõ Tự định nghĩa (đầy đủ 12 phím riêng biệt cho 5 dấu thanh, xóa dấu, mũ `â ê ô`, móc `ơ ư`, trăng `ă`, gạch `đ`, vẫn tương thích ngược cấu hình `BreveHorn` cũ).
   - Bổ sung công tắc bật/tắt **Gõ nhanh `[ ] → ơ ư`** trực tiếp trong tab *Gõ phím* (tự bảo vệ biểu thức lập trình `arr[0]`, `list[i]`).
   - Kết nối trực tiếp danh sách ngoại lệ `RestoreExceptions` vào bộ tự khôi phục từ tiếng Anh khi nhấn `Space` / `Tab` / `Enter`.
2. **Khôi phục dấu E → V (`Alt + Z`) thông minh & mượt mà**:
   - Đặt mặc định phím tắt chuyển nhanh `V ↔ E` về **`Alt + Z`**, tự động chèn xung `VK_CONTROL` triệt tiêu hiện tượng nhảy thanh thực đơn `Alt` (`SC_KEYMENU`) trên ứng dụng Windows.
   - Chế độ khôi phục **Từ vừa gõ** (thay thế tức thì) và **Cả câu vừa gõ** (hộp thoại xem trước `RestoreConfirmWindow` cho phép **chỉnh sửa trực tiếp** câu khôi phục trước khi nhấn `Enter` xác nhận).
3. **Kiểm tra chính tả trực tiếp ngoài luồng Hook & Cửa sổ Từ điển cụm từ**:
   - Tách hoàn toàn truy vấn tọa độ con trỏ `TryGetCaretScreenPosition` sang `ThreadPool` nền để luồng phím `WH_KEYBOARD_LL` luôn phản hồi `< 20 µs`, hiển thị đường gạch chân sóng đỏ cho âm tiết sai chính tả và sóng vàng cho cụm 2–4 từ sai (có tùy chọn bật/tắt riêng trên Word/Excel).
   - Bổ sung cửa sổ độc lập **Từ điển cụm từ (`PhraseDictionaryWindow`)** cùng tab quản lý trực tiếp 201+ quy tắc `RinKey_ChinhTa2Tu.txt`, nhấn `Ctrl + Space` sửa nhanh giữ nguyên chữ HOA/thường và đúng độ dài byte bảng mã `VNI`/`TCVN3`.
4. **Gõ tắt thông minh (kể cả số & ký hiệu) & Gõ tắt từ xa (`Ctrl + Shift + M`)**:
   - Bộ theo dõi token song song hỗ trợ gõ tắt chứa chữ số, dấu gạch chéo và ký hiệu (`k/c → kết cấu`, `m2 → m²`, `đ/c → địa chỉ`, kể cả sau dấu mở ngoặc `(ko`) giữ nguyên kiểu chữ `ko / Ko / KO`.
   - Cửa sổ nổi **Gõ tắt từ xa (`RemoteShortcutWindow`)** bổ sung gợi ý tiền tố thời gian thực và an toàn đa luồng tuyệt đối cho Remote Desktop, UltraViewer, AnyDesk, TeamViewer.
5. **Chuyển mã RTF giữ nguyên định dạng, Tự đổi Font & Bỏ dấu**:
   - Tự động nhận diện văn bản trộn nhiều bảng mã theo **từng Font `\fN` trong RTF** và **từng từ** (`ConvertMixedRtf`), tự động ánh xạ đổi tên Font tương ứng (`.VnTime ↔ Times New Roman ↔ VNI-Times`, `.VnArial ↔ Arial ↔ VNI-Helve`).
   - Bổ sung tùy chọn kết hợp **Bỏ dấu Tiếng Việt** khi chuyển mã Clipboard hoặc chuyển ngay tại chỗ vùng đang bôi đen (`Ctrl + Shift + F9`), bảo toàn tài nguyên Clipboard gốc qua `GetClipboardSequenceNumber()`.
6. **Trình quản lý Font & Google Fonts an toàn kép**:
   - Xác minh đồng thời **mã băm `SHA-256`** và **giấy phép mã nguồn mở (`SIL OFL` / `Apache`)** khi tải 18 bộ Google Fonts tiếng Việt; hỗ trợ cài đặt hàng loạt `.ttf / .otf / .ttc` và bảo vệ font hệ thống Windows.
7. **Tối ưu Game toàn màn hình & Đồng bộ màu khay hệ thống**:
   - Tự phát hiện cửa sổ Game toàn màn hình (`IsWindowBorderlessFullscreen`) để bỏ qua xử lý phím trong `~5 ns`, theo dõi trạng thái giữ phím vật lý chống lặp dấu khi đè phím `WASD`.
   - Đồng bộ tức thì 3 tùy chọn màu biểu tượng **Xanh lá / Xanh dương / Đỏ** trên cả khay hệ thống, thanh điều khiển chính và bảng bật lên (Tray Flyout), hiển thị đúng kiến trúc `x64` / `x86`.
