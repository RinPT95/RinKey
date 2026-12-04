<p align="center">
  <img src="src/RinKey/Assets/RinKey_Logo.png" alt="RinKey RV Logo" width="112" />
</p>

<h1 align="center">RinKey — Bộ gõ Tiếng Việt Zero-Lag cho Windows & macOS</h1>

<p align="center">
  <a href="https://github.com/RinPT95/RinKey/actions/workflows/build-release.yml">
    <img src="https://github.com/RinPT95/RinKey/actions/workflows/build-release.yml/badge.svg" alt="Build & Release" />
  </a>
  <a href="https://github.com/RinPT95/RinKey/releases/latest">
    <img src="https://img.shields.io/github/v/release/RinPT95/RinKey?label=Download&color=16A34A" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-0078D6?logo=windows&logoColor=white" alt="Windows" />
  <img src="https://img.shields.io/badge/macOS-10.15%2B%20Universal%20(Intel%20%26%20M1--M4)-111111?logo=apple&logoColor=white" alt="macOS Universal" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="MIT License" />
  </a>
</p>

<p align="center">
  <strong>Copyright © Tiến Phạm — Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai</strong><br/>
  Facebook: <a href="https://www.facebook.com/rinnpham.81/">https://www.facebook.com/rinnpham.81/</a> ·
  GitHub: <a href="https://github.com/RinPT95/RinKey">https://github.com/RinPT95/RinKey</a>
</p>

---

## Tải về & Cài đặt chính thức

Truy cập mục [**Releases (Phát hành mới nhất)**](https://github.com/RinPT95/RinKey/releases/latest):

| Nền tảng | Tệp tải về | Tương thích |
| :--- | :--- | :--- |
| **Windows (Bộ cài đặt)** | `RinKey_Setup_2.6.0.exe` | Windows 10 / 11 (64-bit) — tự đóng bản cũ, tự khởi động âm thầm |
| **Windows (Portable)** | `RinKey_Portable_2.6.0_win-x64.zip` | Chạy ngay không cần cài (Self-Contained .NET 8 Single-File) |
| **macOS (Bộ cài đặt DMG)** | `RinKey_macOS_Universal_2.6.0.dmg` | **Mọi đời MacBook**: Intel (macOS 10.15 Catalina+) & Apple Silicon (M1/M2/M3/M4) |
| **macOS (App ZIP)** | `RinKey_macOS_Universal_2.6.0.zip` | Giải nén kéo `RinKey.app` vào `Applications` |

---

## Điểm nổi bật trên cả Windows & macOS (v2.6.0)

- **Kiến trúc gốc (Native) siêu mượt, 0.00% CPU khi nghỉ, không giựt lag**:
  - **Windows (`src/RinKey/`)**: C# .NET 8 WPF + Luồng Win32 `WH_KEYBOARD_LL` độc lập ưu tiên `Highest` hoàn toàn phi khóa (Lock-Free O(1) Macro & Flat ComposeTable), Win32 Raw Input bất đồng bộ (`WM_INPUT`) cho chuột 1000Hz–8000Hz, bộ đệm `SendInput` nguyên tử tái sử dụng (kèm xóa chọn Autocomplete thanh địa chỉ Chrome/Excel) và ngủ đông bộ quét CAD khi không mở bản vẽ.
  - **macOS (`macos/`)**: Swift + AppKit + `CGEventTap` trên luồng nền `CFRunLoop` độc lập, đóng gói Universal Binary (`arm64` + `x86_64`), nhẹ ~2 MB, gửi gộp chuỗi Unicode 1 lần và cache sẵn icon Retina.
- **Giao diện Fluent 2 & macOS hiện đại, sắc nét, dễ nhìn**:
  - Cửa sổ co giãn & phóng to linh hoạt, thanh cuộn mảnh hiện đại, phân nhóm trực quan kèm biểu tượng từng mục cài đặt, đổi nhanh Sáng/Tối 1 chạm, bảng Gõ tắt ảo hóa có ô tìm kiếm tức thì và bảng `NSTableView` trực tiếp trên macOS.
  - Thương hiệu đồng nhất: Logo **RV** cùng biểu tượng trạng thái chuẩn **V xanh lá (`#16A34A`)** cho Tiếng Việt và **E đỏ (`#DC2626`)** cho Tiếng Anh, kèm 2 âm sắc riêng biệt.
- **Lõi ngữ âm chuẩn xác tuyệt đối & Bảo vệ tiếng Anh / Code thông minh**:
  - Tự động ghép vần `ươ` hai chiều và `gi+w` tự nhiên (`suawr → sửa`, `nuwocs → nước`, `dduwocj → được`, `nguwoif → người`, `trwongf → trường`, `giwx → giữ`, `giwongf → giường`, `khuayas → khuấy`).
  - Bảo vệ biểu thức lập trình (`arr[0]`, `list[i]`), hoàn nguyên đúp phím chuẩn (`ww → w`, `WW → W`, `[[ → [`, `]] → ]`, `aaa → aa`) và tự khôi phục từ tiếng Anh (`win`, `wit`, `law`, `raw`, `teams`, `coins`...).
  - **Bỏ dấu tự do từ đã gõ trước đó**: Đưa chuột, phím mũi tên hoặc `Backspace` về sau từ cũ để thêm/đổi/xóa dấu ngay lập tức.
- **Chế độ chuyên biệt cho AutoCAD & MicroStation (V7 / SE / V8 / V8i / CE)**: Tự nhận diện phiên bản và font chữ CAD (`.Vn*`, `VNI-*`, `SHX`, `RSC 101–125`, `Arial/Times`...) qua 2 tầng Win32 + UI Automation Ribbon, dán Clipboard nguyên tử chống nháy chữ.
- **Khởi động âm thầm, khóa tổ hợp trong Game & Tự cập nhật 1 chạm**: Tự khóa tổ hợp `Ctrl+Shift` khi đang chơi Game trong danh sách loại trừ (PUBG, CS2...), tạo sẵn HWND ngầm cho `--minimized` / `--replace`, tự phục hồi sau Sleep và kiểm tra/cài bản mới trực tiếp từ GitHub Releases.

---

## Hướng dẫn sử dụng & Lịch sử cập nhật

- 📘 **[Hướng dẫn sử dụng đầy đủ (HUONG_DAN_SU_DUNG.md)](HUONG_DAN_SU_DUNG.md)** — cài đặt, kiểu gõ, phím tắt, gõ tắt, CAD, chuyển mã, xử lý sự cố.
- 📝 **[Lịch sử cập nhật (CHANGELOG.md)](CHANGELOG.md)** — chi tiết toàn bộ thay đổi của v2.6.0 và các phiên bản trước.

---

## Hướng dẫn cài đặt trên MacBook (Lần đầu mở app mã nguồn mở)

1. Tải **`RinKey_macOS_Universal_2.6.0.dmg`**, mở tệp và kéo **`RinKey.app`** vào thư mục **`Applications`**.
2. Nếu macOS báo chưa xác minh nhà phát triển (phần mềm mã nguồn mở miễn phí): mở **Terminal** chạy 1 lệnh `xattr -cr /Applications/RinKey.app` (hoặc chuột phải vào `RinKey.app` → **Open**).
3. Mở **RinKey**, bấm **Cấp quyền Trợ năng** → bật công tắc **RinKey** trong *System Settings → Privacy & Security → Accessibility* là gõ được Tiếng Việt ngay trên mọi ứng dụng.

---

## Biên dịch & Phát hành từ mã nguồn

- **Windows**: Chạy **`RUN_TEST_1CLICK.bat`** (biên dịch, chạy 150+ ca tự kiểm thử & chạy thử) hoặc **`build_all.bat`** (đóng gói `RinKey_Setup_2.6.0.exe`).
- **macOS**: Chạy `./macos/build_macos.sh` → tự đọc `VERSION`, chạy 130+ ca tự kiểm thử và xuất `RinKey_macOS_Universal_2.6.0.dmg` & `.zip`.
- **Đẩy lên GitHub & tự động build song song Windows + macOS**: Nháy đúp **`PUSH_TO_GITHUB_1CLICK.bat`**.

---

## Donate ủng hộ Cafe ☕
- **Ngân hàng:** MB Bank (Ngân hàng Quân đội) — **STK:** `6696669669` (**Tiến Phạm**)
