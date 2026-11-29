<p align="center">
  <img src="src/RinKey/Assets/RinKey_Logo.png" alt="RinKey RV Logo" width="110" />
</p>

<h1 align="center">RinKey — Phần mềm gõ Tiếng Việt hiện đại trên Windows</h1>

<p align="center">
  <a href="https://github.com/duytien19952009-byte/RinKey/actions/workflows/build-release.yml">
    <img src="https://github.com/duytien19952009-byte/RinKey/actions/workflows/build-release.yml/badge.svg" alt="Build & Release" />
  </a>
  <a href="https://github.com/duytien19952009-byte/RinKey/releases/latest">
    <img src="https://img.shields.io/github/v/release/duytien19952009-byte/RinKey?label=Download&color=16A34A" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-0078D6?logo=windows&logoColor=white" alt="Windows 10/11 x64" />
  <img src="https://img.shields.io/badge/.NET%208.0-Self--Contained-512BD4?logo=dotnet&logoColor=white" alt=".NET 8 Self-Contained" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="MIT License" />
  </a>
</p>

<p align="center">
  <strong>Copyright © Tiến Phạm — Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai</strong><br/>
  Facebook: <a href="https://www.facebook.com/rinnpham.81/">https://www.facebook.com/rinnpham.81/</a>
</p>

---

## Tải về & Cài đặt nhanh

Truy cập mục [**Releases (Phát hành mới nhất)**](https://github.com/duytien19952009-byte/RinKey/releases/latest) để tải:
- **`RinKey_Setup_2.1.1.exe`** — Bộ cài đặt chuẩn Windows (tự tạo biểu tượng Desktop, Start Menu, tự khởi động âm thầm cùng Windows và có trình gỡ cài đặt đầy đủ).
- **`RinKey_Portable_2.1.1_win-x64.zip`** — Bản chạy ngay không cần cài đặt (đóng gói tự chủ Self-Contained `.NET 8`, không cần cài thêm thư viện trên máy khác).

---

## Tính năng nổi bật

- **Luồng Hook độc lập siêu mượt (Zero-Stutter)**: Tách bộ lọc bàn phím `WH_KEYBOARD_LL` sang luồng Win32 riêng ở mức ưu tiên `Highest`, gửi phím nguyên tử 1 lần (`SendAtomicReplacement`), tự phục hồi hook sau khi Laptop ngủ dậy (`Sleep` / `Modern Standby`).
- **Logo RV & Biểu tượng trạng thái trực quan**: Biểu tượng chữ **V màu xanh lá** (`#16A34A`) khi gõ Tiếng Việt và **E màu đỏ** (`#DC2626`) khi chuyển Tiếng Anh (hỗ trợ tùy biến màu & 2 âm thanh E/V khác nhau).
- **Chuẩn ngữ âm Tiếng Việt & Bỏ dấu tự do từ đã gõ**:
  - Đặt dấu chính xác khi gõ hết từ mới bỏ dấu (`suawr → sửa`, `luuw → lưu`, `duongfwd → đường`, `nguyenxe → nguyễn`, `khuayas → khuấy`).
  - Chuẩn hóa hoàn nguyên phím đúp (`ww → w`, `WW → W`, `[[ → [`, `]] → ]`, `aaa → aa`, `ass → as`) và bảo vệ phím số Numpad trong chế độ VNI.
  - **Bỏ dấu tự do cho từ đã gõ trước đó**: đưa chuột, phím mũi tên hoặc `Backspace` về ngay sau từ bị quên dấu để thêm/đổi/xóa dấu ngay lập tức.
- **Tab `CAD / MicroStation` chuyên biệt (Font-Aware IME)**: Tự động nhận diện font đang gõ trong AutoCAD & MicroStation V7/SE/V8i/CE (`.Vn*`, `VNI-*`, `SHX`, `Arial/Times`...) để đổi bảng mã tự động, kèm 6 chế độ chuyển nhanh 1 chạm và công cụ **Tự Chẩn Đoán Hệ Thống**.
- **Đầy đủ 18 bảng mã & 7 kiểu gõ**: Unicode, VNI Windows, TCVN3 (ABC), VIQR, CP 1258, VISCII, VPS, BK HCM 1/2, Vietware X/F...; Telex, VNI, VIQR, Telex đơn giản, Telex + VNI, Tự định nghĩa.
- **Khởi động âm thầm & bền bỉ cùng Windows**: Tự động bật khóa `StartupApproved\Run`, hỗ trợ quyền Admin không hỏi UAC qua Task Scheduler (chạy tốt trên Laptop dùng pin), khởi động ngầm gọn gàng dưới khay hệ thống không hiện thông báo mini làm phiền.
- **Giao diện Fluent Win11 Sáng/Tối sắc nét**: Đồng bộ Dark Mode chuẩn Windows App Mode, gói gọn tùy chọn nâng cao bằng `Expander`, chuyển nhanh Giao diện Hiện đại / Cổ điển bằng nút `⇄`.

---

## Phím tắt mặc định

| Chức năng | Phím tắt |
| :--- | :--- |
| Chuyển nhanh Tiếng Việt (`V`) ↔ Tiếng Anh (`E`) | `Ctrl + Shift` (hoặc click chuột trái icon khay hệ thống) |
| Cố định **BẬT Tiếng Việt (`V`)** | `Ctrl + Shift + Alt + Win + F1` |
| Cố định **TẮT Tiếng Việt (`E`)** | `Ctrl + Shift + Alt + Win + F2` |
| Phục hồi từ gốc (khi gõ nhầm từ tiếng Anh) | `Ctrl + SPACE` |
| Chuyển nhanh cơ chế `Hook` ↔ `IME` | `Shift + Alt` |
| Reset bộ gõ & làm mới bố cục bàn phím | `Ctrl + Shift + Alt + F12` hoặc `Space` |
| Bật/Tắt nhanh các chức năng `F1..F11` | Tùy chỉnh đầy đủ trong Tab **Phím tắt** |

---

## Biên dịch & Tự kiểm thử từ mã nguồn

Yêu cầu trên Windows: [.NET 8.0 SDK (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) *(và [Inno Setup 6](https://jrsoftware.org/isinfo.php) nếu build `Setup.exe` tại máy)*.

- **Chạy thử & tự kiểm thử 75+ ca test (1-Click)**: Nháy đúp **`RUN_TEST_1CLICK.bat`**.
- **Đóng gói Bộ cài đặt + Portable (1-Click)**: Nháy đúp **`build_all.bat`**.
- **Đẩy lên GitHub & kích hoạt CI/CD build `Setup.exe`**: Nháy đúp **`PUSH_TO_GITHUB_1CLICK.bat`**.

---

## Donate ủng hộ Cafe ☕

Nếu RinKey giúp ích cho công việc hằng ngày của bạn, mời tác giả một ly cà phê để tiếp thêm động lực duy trì và phát triển:

- **Ngân hàng:** MB Bank (Ngân hàng Quân đội)
- **Số tài khoản:** `6696669669`
- **Chủ tài khoản:** Tiến Phạm

## Giấy phép

Phát hành theo giấy phép mã nguồn mở [**MIT License**](LICENSE).
