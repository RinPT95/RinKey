<p align="center">
  <img src="src/RinKey/Assets/RinKey_Logo.png" alt="RinKey RV Logo" width="112" />
</p>

<h1 align="center">RinKey v2.8.2 — Bộ gõ Tiếng Việt Zero-Lag cho Windows (64-bit / 32-bit) & macOS</h1>

<p align="center">
  <a href="https://github.com/RinPT95/RinKey/actions/workflows/build-release.yml">
    <img src="https://github.com/RinPT95/RinKey/actions/workflows/build-release.yml/badge.svg" alt="Build & Release" />
  </a>
  <a href="https://github.com/RinPT95/RinKey/releases/latest">
    <img src="https://img.shields.io/github/v/release/RinPT95/RinKey?label=Download&color=16A34A" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64%20%26%20x86)-0078D6?logo=windows&logoColor=white" alt="Windows" />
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
| **Windows 64-bit (Bộ cài đặt)** | `RinKey_Setup_2.8.2.exe` | Windows 10 / 11 (64-bit) — tự đóng bản cũ, tự khởi động âm thầm |
| **Windows 32-bit (Bộ cài đặt)** | `RinKey_Setup_2.8.2_x86.exe` | Windows 32-bit / 64-bit — tương thích mọi máy văn phòng |
| **Windows 64-bit (Portable)** | `RinKey_Portable_2.8.2_win-x64.zip` | Chạy ngay 1 tệp `RinKey.exe` duy nhất (Self-Contained, không cần cài .NET) |
| **Windows 32-bit (Portable)** | `RinKey_Portable_2.8.2_win-x86.zip` | Chạy ngay 1 tệp `RinKey.exe` 32-bit duy nhất |
| **macOS (Bộ cài đặt DMG)** | `RinKey_macOS_Universal_2.8.2.dmg` | **Mọi đời MacBook**: Intel (macOS 10.15+) & Apple Silicon (M1–M4) |
| **macOS (App ZIP)** | `RinKey_macOS_Universal_2.8.2.zip` | Giải nén kéo `RinKey.app` vào `Applications` |

---

## 10 Điểm nổi bật của RinKey v2.8.2

1. **Gõ tiếng Việt linh hoạt: Telex, VNI, VIQR & Kiểu gõ tự định nghĩa tách biệt**:
   - Hỗ trợ đầy đủ Telex, VNI, VIQR, Telex đơn giản 1/2, Telex+VNI và **Kiểu gõ tự định nghĩa 12 phím riêng biệt** cho từng dấu thanh (`s f r x j z`), dấu mũ (`â ê ô`), móc (`ơ ư`), trăng (`ă`) và chữ `đ`.
   - Tùy chọn đặt dấu kiểu mới (`oà, uý`) hoặc kiểu cũ (`òa, úy`), công tắc gõ nhanh `[ ] → ơ ư` (bảo vệ `arr[0]`), tự viết hoa đầu câu, bỏ dấu tự do cho từ đã gõ trước đó.
   - Tự khôi phục từ tiếng Anh thông minh khi gõ song ngữ (có danh sách ngoại lệ riêng) và **tự động tắt tiếng Việt trong ô mật khẩu**.
2. **Khôi phục dấu ngay khi quên bật tiếng Việt (`E → V`)**:
   - Lỡ gõ ở chế độ tiếng Anh (`Tooi gox cumj.`)? Chỉ cần nhấn phím chuyển `E → V` (**Mặc định `Alt + Z`**, không nhảy thanh thực đơn `Alt`), RinKey tự động khôi phục thành `Tôi gõ cụm.`.
   - Hỗ trợ chế độ khôi phục **từ vừa gõ** (tức thì) hoặc **cả câu vừa gõ** (hộp xem trước cho phép chỉnh sửa trước khi xác nhận).
3. **Kiểm tra chính tả trực tiếp & Gợi ý sửa cụm từ 2–4 từ (`201+` mẫu)**:
   - Gạch chân sóng trực tiếp trên màn hình ngoài luồng Hook (`< 20 µs`, có tùy chọn tắt trong Word/Excel).
   - Tích hợp sẵn **201 mẫu cụm từ tiếng Việt hay viết sai** (`RinKey_ChinhTa2Tu.txt`), nhấn **`Ctrl + Space`** để thay nhanh giữ nguyên chữ HOA/thường, kèm **cửa sổ Từ điển cụm từ** độc lập để thêm/sửa/xóa dễ dàng.
4. **Gõ tắt thông minh & Gõ tắt từ xa (`Ctrl + Shift + M`)**:
   - Giữ nguyên kiểu chữ (`ko → không`, `Ko → Không`, `KO → KHÔNG`), hỗ trợ cả chữ số và ký hiệu (`k/c`, `m2`, `đ/c`), lưu tại `RinKey_GoTat.txt` (UTF-8).
   - Khung nổi **Gõ tắt từ xa (`Ctrl + Shift + M`)** có gợi ý trực tiếp và gửi qua Clipboard ổn định cho **Remote Desktop, UltraViewer, AnyDesk, TeamViewer**.
5. **Tự động nhận diện bảng mã theo Font chữ (Office & CAD)**:
   - Hỗ trợ **18 bảng mã tiếng Việt** (Unicode dựng sẵn, Unicode tổ hợp, TCVN3-ABC, VNI Windows, VIQR, VISCII, VPS, BK HCM 1/2...).
   - Tự động chuyển bảng mã theo font đang dùng trong **Word, Excel, PowerPoint** (Office COM) và **AutoCAD, ZWCAD, BricsCAD, MicroStation V7/SE/V8/V8i/CE** (Win32 + UI Automation).
6. **Chuyển mã văn bản, Bỏ dấu & Đổi Font giữ nguyên định dạng RTF**:
   - Tự động nhận diện văn bản trộn nhiều bảng mã theo **từng Font `\fN` trong RTF** và **từng từ**, tự đổi tên font tương ứng (`.VnTime ↔ Times New Roman ↔ VNI-Times`) giữ nguyên in đậm, nghiêng, màu sắc, bảng biểu Word.
   - Chuyển nhanh qua Clipboard hoặc bôi đen nhấn **`Ctrl + Shift + F9`** chuyển ngay tại chỗ, kết hợp công cụ **Bỏ dấu** và đổi HOA/thường.
7. **Trình quản lý Font chữ & Google Fonts an toàn kép**:
   - Tìm kiếm font đã cài trên Windows, phân loại bảng mã, gỡ bỏ an toàn (bảo vệ font hệ thống), cài hàng loạt `.ttf/.otf/.ttc`.
   - Tải và cài trực tiếp **18 bộ Google Fonts tiếng Việt** với xác minh kép **mã băm `SHA-256`** + **giấy phép mã nguồn mở (`SIL OFL` / `Apache`)**.
8. **Tối ưu riêng cho từng ứng dụng & Chế độ Game Zero-Lag**:
   - Tự nhớ trạng thái `V/E` riêng cho từng ứng dụng, danh sách loại trừ, quy tắc ép chế độ **Hook / IME / Clipboard** theo `.exe`.
   - Tự động nhận diện **Game toàn màn hình (`~5 ns` bypass)** và theo dõi phím đè vật lý nên không bao giờ giật chuột (Raw Input `0ms`) hay kẹt phím `WASD`.
9. **Giao diện Fluent 2 hiện đại, 3 màu khay hệ thống & Tích hợp hệ thống**:
   - Giao diện Sáng / Tối / Theo hệ thống, song ngữ **Tiếng Việt / English**, hỗ trợ màn hình độ phân giải cao (High-DPI), chế độ Hiện đại & Gọn nhẹ.
   - Tùy chọn 3 màu biểu tượng khay hệ thống (**Xanh lá / Xanh dương / Đỏ**), tự khởi động cùng Windows quyền Admin không hỏi UAC và tự cập nhật xác minh `SHA-256`.

---

## Tài liệu hướng dẫn & Lịch sử cập nhật

- 📘 **[Hướng dẫn sử dụng đầy đủ (HUONG_DAN_SU_DUNG.md)](HUONG_DAN_SU_DUNG.md)** — cài đặt, kiểu gõ, khôi phục E→V, từ điển 201 cụm từ, gõ tắt từ xa, CAD, chuyển mã RTF, quản lý Font.
- 📝 **[Lịch sử cập nhật từ cũ tới mới (CHANGELOG.md)](CHANGELOG.md)** — đầy đủ toàn bộ các mốc phiên bản từ `v1.0.0` → `v2.8.2`.

---

## Biên dịch & Phát hành từ mã nguồn

- **Windows**: Chạy **`build_portable.bat`** (biên dịch cả `win-x64` và `win-x86`), **`RUN_TEST_1CLICK.bat`** (chạy 230+ ca tự kiểm thử tự động) hoặc **`build_all.bat`** (đóng gói đầy đủ Setup + Portable).
- **macOS**: Chạy `./macos/build_macos.sh` → tự đọc `VERSION`, chạy tự kiểm thử và xuất `RinKey_macOS_Universal_2.8.2.dmg` & `.zip`.
- **Đẩy lên GitHub & tự động build song song Windows (64/32-bit) + macOS**: Nháy đúp **`PUSH_TO_GITHUB_1CLICK.bat`**.

---

## Donate ủng hộ Cafe ☕
- **Ngân hàng:** MB Bank (Ngân hàng Quân đội) — **STK:** `6696669669` (**Tiến Phạm**)
