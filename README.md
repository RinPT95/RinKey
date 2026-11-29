<p align="center">
  <img src="src/RinKey/Assets/RinKey_Logo.png" alt="RinKey RV Logo" width="110" />
</p>

<h1 align="center">RinKey — Phần mềm gõ Tiếng Việt cho Windows & macOS</h1>

<p align="center">
  <a href="https://github.com/duytien19952009-byte/RinKey/actions/workflows/build-release.yml">
    <img src="https://github.com/duytien19952009-byte/RinKey/actions/workflows/build-release.yml/badge.svg" alt="Build & Release" />
  </a>
  <a href="https://github.com/duytien19952009-byte/RinKey/releases/latest">
    <img src="https://img.shields.io/github/v/release/duytien19952009-byte/RinKey?label=Download&color=16A34A" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-0078D6?logo=windows&logoColor=white" alt="Windows" />
  <img src="https://img.shields.io/badge/macOS-10.15%2B%20Universal%20(Intel%20%26%20M1--M4)-111111?logo=apple&logoColor=white" alt="macOS Universal" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="MIT License" />
  </a>
</p>

<p align="center">
  <strong>Copyright © Tiến Phạm — Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai</strong><br/>
  Facebook: <a href="https://www.facebook.com/rinnpham.81/">https://www.facebook.com/rinnpham.81/</a>
</p>

---

## Tải về & Cài đặt chính thức

Truy cập mục [**Releases (Phát hành mới nhất)**](https://github.com/duytien19952009-byte/RinKey/releases/latest):

| Nền tảng | Tệp tải về | Tương thích |
| :--- | :--- | :--- |
| **Windows (Cài đặt)** | `RinKey_Setup_2.4.2.exe` | Windows 10 / 11 (64-bit) — tự khởi động âm thầm |
| **Windows (Portable)** | `RinKey_Portable_2.4.2_win-x64.zip` | Chạy ngay không cần cài (Self-Contained .NET 8) |
| **macOS (Cài đặt DMG)** | `RinKey_macOS_Universal_2.4.2.dmg` | **Mọi đời MacBook**: Intel (macOS 10.15 Catalina+) & Apple Silicon (M1/M2/M3/M4) |
| **macOS (App ZIP)** | `RinKey_macOS_Universal_2.4.2.zip` | Giải nén kéo `RinKey.app` vào `Applications` |

---

## Điểm nổi bật trên cả Windows & macOS

- **Kiến trúc gốc (Native) siêu mượt không giựt lag**:
  - **Windows (`src/RinKey/`)**: C# .NET 8 WPF + Luồng Win32 `WH_KEYBOARD_LL` độc lập ưu tiên `Highest`, gửi phím nguyên tử 1 lần (`SendAtomicReplacement`).
  - **macOS (`macos/`)**: Swift + AppKit + `CGEventTap` Universal Binary (`arm64` + `x86_64`), nhẹ ~2 MB, tự động hỗ trợ Dark/Light Mode macOS.
- **Logo RV & Biểu tượng trạng thái trực quan**: Chữ **V màu xanh lá** (`#16A34A`) khi gõ Tiếng Việt và **E màu đỏ** (`#DC2626`) khi chuyển Tiếng Anh, kèm 2 âm thanh E/V riêng biệt.
- **Lõi ngữ âm chuẩn & Bỏ dấu tự do từ đã gõ**:
  - Đặt dấu chuẩn khi gõ hết từ mới bỏ dấu (`suawr → sửa`, `luuw → lưu`, `duongfwd → đường`, `nguyenxe → nguyễn`, `khuayas → khuấy`).
  - Hoàn nguyên đúp phím chuẩn (`ww → w`, `WW → W`, `[[ → [`, `]] → ]`, `aaa → aa`, `ass → as`) và bảo vệ phím số Numpad.
  - **Bỏ dấu tự do từ đã gõ trước đó**: Đưa chuột, phím mũi tên hoặc `Backspace` về sau từ cũ để thêm/đổi/xóa dấu ngay lập tức.
- **Chế độ chuyên biệt cho AutoCAD & MicroStation (V7 / SE / V8 / V8i / CE)**: Tự nhận diện ứng dụng & font chữ CAD (`.Vn*`, `VNI-*`, `SHX`, `Arial/Times`...) để đổi bảng mã tự động trên cả Windows và AutoCAD for Mac.
- **Khởi động âm thầm cùng hệ thống**: Không hiện thông báo mini làm phiền; tự phục hồi bộ lọc phím sau khi Sleep/Wake.

---

## Hướng dẫn cài đặt trên MacBook (Lần đầu mở app mã nguồn mở)

1. Tải **`RinKey_macOS_Universal_2.4.2.dmg`**, mở tệp và kéo **`RinKey.app`** vào thư mục **`Applications`**.
2. Nếu macOS báo chưa xác minh nhà phát triển (vì là phần mềm mã nguồn mở miễn phí): mở **Terminal** chạy 1 lệnh `xattr -cr /Applications/RinKey.app` (hoặc chuột phải vào `RinKey.app` → **Open**).
3. Mở **RinKey**, bấm **Mở Cài đặt Trợ năng** → bật công tắc **RinKey** trong *System Settings → Privacy & Security → Accessibility* là gõ được Tiếng Việt ngay trên mọi ứng dụng!

---

## Biên dịch từ mã nguồn

- **Windows**: Chạy **`RUN_TEST_1CLICK.bat`** (kiểm thử & chạy thử) hoặc **`build_all.bat`** (đóng gói `Setup.exe`).
- **macOS (trên máy Mac có Command Line Tools)**: Chạy `./macos/build_macos.sh 2.4.2` → tự xuất `RinKey_macOS_Universal_2.4.2.dmg` & `.zip`.
- **Tự động build cả Windows + macOS trên GitHub Actions**: Chạy **`PUSH_TO_GITHUB_1CLICK.bat`**.

---

## Donate ủng hộ Cafe ☕
- **Ngân hàng:** MB Bank (Ngân hàng Quân đội) — **STK:** `6696669669` (**Tiến Phạm**)
