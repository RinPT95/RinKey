<p align="center">
  <img src="src/RinKey/Assets/RinKey_Logo.png" alt="RinKey RV Logo" width="110" />
</p>

<h1 align="center">RinKey — Phần mềm gõ Tiếng Việt cho Windows & macOS</h1>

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
| **Windows (Cài đặt)** | `RinKey_Setup_2.5.0.exe` | Windows 10 / 11 (64-bit) — tự đóng bản cũ, tự khởi động âm thầm |
| **Windows (Portable)** | `RinKey_Portable_2.5.0_win-x64.zip` | Chạy ngay không cần cài (Self-Contained .NET 8) |
| **macOS (Cài đặt DMG)** | `RinKey_macOS_Universal_2.5.0.dmg` | **Mọi đời MacBook**: Intel (macOS 10.15 Catalina+) & Apple Silicon (M1/M2/M3/M4) |
| **macOS (App ZIP)** | `RinKey_macOS_Universal_2.5.0.zip` | Giải nén kéo `RinKey.app` vào `Applications` |

---

## Điểm nổi bật trên cả Windows & macOS

- **Kiến trúc gốc (Native) siêu mượt không giựt lag**:
  - **Windows (`src/RinKey/`)**: C# .NET 8 WPF + Luồng Win32 `WH_KEYBOARD_LL` độc lập ưu tiên `Highest`, Win32 Raw Input bất đồng bộ (`WM_INPUT`) cho chuột 1000Hz–8000Hz và gửi phím nguyên tử 1 lần không cấp phát rác GC (`SendAtomicReplacement`).
  - **macOS (`macos/`)**: Swift + AppKit + `CGEventTap` chạy trên luồng nền `CFRunLoop` độc lập, đóng gói Universal Binary (`arm64` + `x86_64`), nhẹ ~2 MB, gửi gộp chuỗi Unicode 1 lần và tự đồng bộ Dark/Light Mode.
- **Nhận diện thương hiệu đồng nhất**: Logo **RV** cùng bộ biểu tượng trạng thái cố định chuẩn thương hiệu **V xanh lá (`#16A34A`)** cho Tiếng Việt và **E đỏ (`#DC2626`)** cho Tiếng Anh, kèm 2 âm thanh E/V riêng biệt.
- **Lõi ngữ âm chuẩn & Bỏ dấu tự do từ đã gõ**:
  - Đặt dấu chuẩn khi gõ hết từ mới bỏ dấu (`suawr → sửa`, `luuw → lưu`, `duongfwd → đường`, `nguyenxe → nguyễn`, `khuayas → khuấy`).
  - Hoàn nguyên đúp phím chuẩn (`ww → w`, `WW → W`, `[[ → [`, `]] → ]`, `aaa → aa`, `ass → as`) và bảo vệ phím số Numpad.
  - **Bỏ dấu tự do từ đã gõ trước đó**: Đưa chuột, phím mũi tên hoặc `Backspace` về sau từ cũ để thêm/đổi/xóa dấu ngay lập tức.
- **Chế độ chuyên biệt cho AutoCAD & MicroStation (V7 / SE / V8 / V8i / CE)**: Tự nhận diện phiên bản và font chữ CAD (`.Vn*`, `VNI-*`, `SHX`, `RSC 101–125`, `Arial/Times`...) qua 2 tầng Win32 + UI Automation Ribbon để đổi bảng mã tự động trên Windows và AutoCAD/MicroStation for Mac.
- **Khởi động âm thầm, tự phục hồi & Tự cập nhật 1 chạm**: Khởi động ngầm không hiện thông báo mini, tự phục hồi hook sau Sleep/Wake, tự động đóng bản cũ chạy quyền Admin (`WM_EXIT_RINKEY` / `--replace`) và kiểm tra/tải bản mới trực tiếp từ GitHub Releases.

---

## Hướng dẫn cài đặt trên MacBook (Lần đầu mở app mã nguồn mở)

1. Tải **`RinKey_macOS_Universal_2.5.0.dmg`**, mở tệp và kéo **`RinKey.app`** vào thư mục **`Applications`**.
2. Nếu macOS báo chưa xác minh nhà phát triển (phần mềm mã nguồn mở miễn phí): mở **Terminal** chạy 1 lệnh `xattr -cr /Applications/RinKey.app` (hoặc chuột phải vào `RinKey.app` → **Open**).
3. Mở **RinKey**, bấm **Cấp quyền Trợ năng** → bật công tắc **RinKey** trong *System Settings → Privacy & Security → Accessibility* là gõ được Tiếng Việt ngay trên mọi ứng dụng.

---

## Biên dịch & Phát hành từ mã nguồn

- **Windows**: Chạy **`RUN_TEST_1CLICK.bat`** (biên dịch, chạy 85+ ca tự kiểm thử & chạy thử) hoặc **`build_all.bat`** (đóng gói `RinKey_Setup_2.5.0.exe`).
- **macOS**: Chạy `./macos/build_macos.sh` → tự đọc `VERSION`, chạy 82 ca tự kiểm thử và xuất `RinKey_macOS_Universal_2.5.0.dmg` & `.zip`.
- **Đẩy lên GitHub & tự động build song song Windows + macOS**: Nháy đúp **`PUSH_TO_GITHUB_1CLICK.bat`**.

---

## Donate ủng hộ Cafe ☕
- **Ngân hàng:** MB Bank (Ngân hàng Quân đội) — **STK:** `6696669669` (**Tiến Phạm**)
