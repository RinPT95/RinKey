# Báo cáo nghiệm thu — RinKey v2.8.4

Quy trình đã áp dụng: **Phân tích → Lập kế hoạch → Viết mã → Tìm nguyên nhân gốc → Kiểm thử chạy thật → Review chéo bởi AI độc lập (2 vòng) → Kiểm thử giao diện có ảnh chụp → Báo cáo**.

## 1. Kết quả theo từng yêu cầu

| # | Yêu cầu | Trạng thái | Cách xử lý (tóm tắt) |
|---|---|---|---|
| 1 | Thẻ “Ứng dụng: RinKey” bị khuất | ✅ | Thẻ trạng thái dùng 1 khối chữ tự xuống dòng, căn giữa, chừa đủ chỗ cho dấu chồng (`Ứ`); kiểm tra ở kích thước nhỏ nhất, mặc định, phóng to toàn màn hình. |
| 2 | Chrome / mọi app: gõ nhanh lần đầu không nhận tiếng Việt | ✅ | Làm nóng (JIT warm-up) lõi gõ + hàm Win32 **trước** khi cài Hook; bỏ Regex biên dịch lúc chạy; đọc tiêu đề cửa sổ không chặn; nhận diện Chrome theo lớp cửa sổ khi chưa có tên tiến trình; tạm bỏ UI Automation 2,5 giây đầu khi trình duyệt vừa nhận focus. |
| 3 | Gõ nhanh `QĐ` ra `QDD` | ✅ | `dd` sau phụ âm → `đ` ở mọi vị trí (`QDD→QĐ`, `BDDS→BĐS`, `HDDND→HĐND`, VNI `qd9→qđ`), gõ thêm `d` để sửa (`QDDD→QDD`); `đ` chỉ tạo khi chưa có nguyên âm đứng trước nên `add`, `odd`, `wedding`, `Model9` không bị ảnh hưởng. |
| 4 | Tự nhận diện & đồng bộ Vie/Eng mọi app | ✅ | Phím Space/Tab/Enter khi tự khôi phục được gửi lại **cùng lô nguyên tử**, giữ Shift, scan code, phím mở rộng → không nuốt/đảo chữ khi gõ nhanh. |
| 5 | Nhãn “Cập nhật phần mềm” | ✅ | Đã đúng nhãn (xem ảnh 03b). |
| 6 | Zero-lag chạy ngầm, không hiện trên UI | ✅ | Dòng thông số kỹ thuật đã ẩn; lõi tốc độ cao giữ nguyên. |
| 7 | Bỏ “Open Source” / “mã nguồn mở” | ✅ | Huy hiệu chỉ còn `v2.8.4`; dòng phụ không còn “mã nguồn mở”. |
| 8 | Bỏ “Ban Quản lý dự án … Đồng Nai” | ✅ | Còn `Copyright © Tiến Phạm` (app, LICENSE, README, installer, macOS). |
| 9 | Rà soát mọi công cụ | ✅ | Đọc lại toàn bộ 60+ trình xử lý; chỉ sửa nhãn nút “Sao chép STK” và căn lề; còn lại hoạt động đúng tên/chức năng. |
| 10 | Bỏ dòng “Hook · RawInput 0ms”, căn giữa | ✅ | Ảnh 01/02/09. |
| 11 | Hiệu ứng phóng to / thu nhỏ khi mở – đóng | ✅ | Dashboard, Mini Flyout, Menu khay; cửa sổ chính làm mờ cả khung (layered alpha tạm thời). |
| 12 | Chữ thanh tiêu đề bị lệch lên | ✅ | Chung đường cơ sở, căn giữa dọc (ảnh 02). |

## 2. Kiểm thử đã chạy thật

| Bộ kiểm thử | Môi trường | Kết quả |
|---|---|---|
| Self-test Windows (`RinKey.exe --selftest`) | Bản publish win-x64 chạy trên Wine 9 + Xvfb | **308/308 ĐẠT** |
| Self-test lõi macOS (`VietnameseEngine.swift`, `EncodingConverter.swift`, `SelfTestRunner.swift`) | Swift 5.10.1 biên dịch thật trên Linux | **177/177 ĐẠT** |
| Build Windows | .NET 8 SDK, Release | 0 lỗi, 0 cảnh báo |
| Smoke test mở cửa sổ + bấm nút đóng (hiệu ứng thật, không tắt animation) | Wine + Xvfb + xdotool | Mở hiển thị đầy đủ; đóng ẩn xuống khay; không có crash.log |
| Chụp giao diện tự động (`--ui-snapshot`) | Wine + Xvfb | 11 ảnh, đã xem từng ảnh |

Ca kiểm thử mới tiêu biểu: `QDD→QĐ`, `qdd→qđ`, `QdD→QĐ`, `QDDD→QDD`, `BDDS→BĐS`, `HDDND→HĐND`, `PGDD→PGĐ`, `dd→đ`, `ddd→dd`, `duongfwd→đường`, VNI `qd9/QD9/bd9s/bds9`, bảo vệ `add/odd/reddit/hidden/middle/buddy/wedding/padding/address`, VNI `Model9/iPad9/Redmi9/Android9`, viết tắt có Đ không bị tự khôi phục, `window` vẫn được khôi phục, nhận diện trình duyệt theo lớp cửa sổ, Spotify (CEF) không bị coi là trình duyệt, bản quyền chỉ còn tác giả.

## 3. Review chéo độc lập

**Vòng 1:** 0 BLOCKER, 2 HIGH, 4 MEDIUM, 6 LOW. Đã sửa: cả 2 HIGH (`đ` sau nguyên âm với VNI `9`; mất Shift / gửi trễ ở chế độ Clipboard), 4 MEDIUM (nhận diện nhầm app CEF là trình duyệt; UIA bị tắt vĩnh viễn trên trình duyệt; thiếu scan code; hiệu ứng để lại khung trống), các LOW quan trọng (prelink P/Invoke, đuôi URL, thanh tác vụ tự ẩn / màn hình nhỏ DPI cao).
**Vòng 2:** không có BLOCKER/HIGH mới; 2 MEDIUM còn lại (Shift phải có thể bị kẹt; cần `RedrawWindow` sau khi bỏ layered) → **đã sửa**.
Không đổi (ghi chú): thứ tự phím ở nhánh IME có từ trước (không phải lỗi mới); rủi ro nhân đôi phím nếu Hook vượt timeout của Windows là giới hạn vốn có, đã giảm bằng warm-up.

## 4. Ảnh giao diện

````carousel
![Kích thước nhỏ nhất — thẻ “Ứng dụng” đầy đủ, căn giữa, tiêu đề thẳng hàng](screenshots/02_dashboard_compact_minsize.png)
<!-- slide -->
![Dashboard mặc định](screenshots/01_dashboard_dark_bento.png)
<!-- slide -->
![Phóng to toàn màn hình](screenshots/09_dashboard_maximized.png)
<!-- slide -->
![Thông tin — không còn Open Source / mã nguồn mở, bản quyền gọn](screenshots/05_dashboard_about_concise.png)
<!-- slide -->
![Khung hình giữa hiệu ứng phóng to / thu nhỏ](screenshots/10_zoom_transition_midframe.png)
<!-- slide -->
![Cập nhật phần mềm](screenshots/03b_dashboard_system_update.png)
<!-- slide -->
![Mini Flyout khay hệ thống](screenshots/06_tray_mini_flyout_dark.png)
<!-- slide -->
![Giao diện sáng](screenshots/08_dashboard_light_adaptive.png)
````

> [!NOTE]
> Ảnh chụp trong Wine dùng font DejaVu Sans thay cho Segoe UI của Windows, nên nét chữ hơi khác máy thật.

## 5. Lưu ý khi nghiệm thu

> [!IMPORTANT]
> - Thời gian phản hồi Hook và hiệu ứng làm mờ cả khung cửa sổ cần thử thêm trên **Windows 10/11 thật** (môi trường này là Wine).
> - Phần giao diện macOS (AppKit) chưa biên dịch được ở đây; lõi gõ macOS đã biên dịch và test thật.
> - Đánh đổi có chủ ý: phụ âm + `dd` luôn thành `Đ` (vd. `HDD → HĐ`); muốn giữ `HDD` thì gõ thêm một `d` (`HDDD → HDD`).
