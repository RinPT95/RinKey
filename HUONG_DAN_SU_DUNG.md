# Hướng dẫn sử dụng toàn diện RinKey v2.8.3

RinKey là bộ gõ Tiếng Việt miễn phí, mã nguồn mở dành cho **Windows 10/11 (hỗ trợ cả 64-bit và 32-bit)** và **macOS 10.15+ (Intel & Apple Silicon M1–M4)**, kết hợp hiệu năng gõ phím siêu mượt với bộ công cụ xử lý văn bản, chính tả cụm từ, chuyển mã RTF và quản lý font hằng ngày.

---

## 1. Cài đặt & Chạy Portable

### Windows (64-bit & 32-bit)
- **Bản Portable (Không cần cài đặt)**: Giải nén `RinKey_Portable_2.8.3_win-x64.zip` (hoặc `win-x86.zip` cho Windows 32-bit) ra một thư mục cố định (ví dụ `D:\Apps\RinKey`) rồi chạy ngay tệp `RinKey.exe` duy nhất (đã đóng gói tự thân Self-Contained, không cần cài thêm .NET).
- **Bộ cài đặt tự động**: Chạy `RinKey_Setup_2.8.3.exe` (64-bit) hoặc `RinKey_Setup_2.8.3_x86.exe` (32-bit). Trình cài đặt sẽ tự động đóng phiên bản cũ đang chạy (kể cả khi đang chạy quyền Administrator) và nâng cấp mượt mà.
- Nếu Windows SmartScreen hiện cảnh báo lần đầu, chọn **More info → Run anyway**.

### macOS Universal
1. Mở `RinKey_macOS_Universal_2.8.3.dmg`, kéo `RinKey.app` vào thư mục **Applications**.
2. Nếu macOS báo chưa xác minh nhà phát triển: chuột phải vào `RinKey.app` → **Open**, hoặc chạy trong Terminal: `xattr -cr /Applications/RinKey.app`.
3. Mở RinKey → bấm **Cấp quyền Trợ năng** → bật công tắc **RinKey** trong *System Settings → Privacy & Security → Accessibility*.

---

## 2. Biểu tượng khay hệ thống & 3 bề mặt điều khiển đồng bộ

- **Chế độ Vie (`V`)**: Tùy chọn 3 màu sắc nét trong tab *Hệ thống*: **Xanh lá (`#10B981`)**, **Xanh dương (`#0EA5E9`)** hoặc **Đỏ (`#EF4444`)**.
- **Chế độ Eng (`E`)**: Tự động đổi màu tương phản và phát âm báo trầm riêng biệt (có thể bật/tắt âm thanh).
- **Thao tác chuột trên Windows**:
  - **Bấm chuột trái 1 lần**: Mở **Bảng điều khiển nhanh (Mini Flyout)** (có công tắc trong tab *Hệ thống* để đổi thành chuyển nhanh `Vie ↔ Eng` nếu muốn).
  - **Bấm chuột giữa**: Chuyển nhanh tức thì `Vie ↔ Eng`.
  - **Nháy đúp chuột trái**: Mở cửa sổ **Bảng điều khiển chi tiết (Dashboard)**.
  - **Bấm chuột phải**: Mở **Menu ngữ cảnh kính mờ (Custom Glassmorphic Tray Menu)** với các menu con bật ngang tự tránh tràn màn hình.

---

## 3. Gõ Tiếng Việt linh hoạt & Khôi phục dấu E → V

### Các kiểu gõ hỗ trợ
- **Telex (mặc định)**: `aa ee oo → â ê ô`, `aw ow uw → ă ơ ư`, `w → ư`, `dd → đ`, dấu `s f r x j` (sắc, huyền, hỏi, ngã, nặng), `z` xóa dấu, `[ ] → ơ ư` (có công tắc bật/tắt riêng, tự bảo vệ `arr[0]`, `list[i]`).
- **VNI**: `1–5` là dấu thanh, `6` mũ (`â ê ô`), `7` móc (`ơ ư`), `8` trăng (`ă`), `9` gạch (`đ`).
- **VIQR, Telex đơn giản 1/2, Telex + VNI**.
- **Tự định nghĩa (Custom — 12 phím riêng biệt)**: Bấm nút bánh răng cạnh ô *Kiểu gõ* để gán phím riêng cho từng dấu thanh, xóa dấu, mũ `Â / Ê / Ô`, **Móc (`ơ / ư`)**, **Trăng (`ă`)** và **Chữ `đ`**.

### Bảo vệ tiếng Anh, danh sách ngoại lệ & Ô mật khẩu
- Tự động khôi phục từ tiếng Anh khi nhấn `Space / Tab / Enter` (`win, with, law, teams, coins...`). Nếu muốn giữ nguyên các từ viết tắt riêng (ví dụ `ko, dc, sdt`), nhập vào ô **Danh sách ngoại lệ** trong tab *Gõ phím*.
- **Tự động tắt Tiếng Việt trong ô mật khẩu**: RinKey tự phát hiện thuộc tính `ES_PASSWORD` / UIA Password để tạm ngừng xử lý dấu và không lưu bộ đệm khi đăng nhập.

### Khôi phục dấu khi quên bật Tiếng Việt (`E → V`, mặc định `Alt + Z`)
- Khi lỡ gõ tiếng Việt ở chế độ `Eng` (ví dụ `Tooi gox cumj.`), chỉ cần nhấn tổ hợp **`Alt + Z`** (hoặc **`Ctrl + Shift`**):
  - **Chế độ Từ vừa gõ**: Thay thế ngay lập tức từ trước con trỏ thành tiếng Việt có dấu.
  - **Chế độ Cả câu**: Hiện hộp thoại xem trước cho phép bạn **sửa lại trực tiếp nội dung** rồi nhấn `Enter` để thay thế cả câu.

---

## 4. Kiểm tra chính tả trực tiếp & Từ điển 201 cụm từ

- Khi đang gõ, RinKey tự động hiển thị đường gạch chân sóng đỏ dưới âm tiết sai cấu trúc tiếng Việt và gạch chân sóng vàng kèm gợi ý nổi khi phát hiện cụm 2–4 từ hay viết sai (ví dụ: *sắp sếp → sắp xếp, chín mùi → chín muồi, vô hình chung → vô hình trung, chuẩn đoán → chẩn đoán...*).
- Nhấn **`Ctrl + Space`** để thay thế ngay cụm từ đúng (giữ nguyên chữ HOA/thường).
- Có thể tắt riêng gạch chân trên **Word / Excel** nếu muốn dùng bộ kiểm tra sẵn có của Office.
- Quản lý danh sách tại **Tab Từ điển 201 cụm** hoặc bấm nút **Cửa sổ Từ điển cụm từ** (dữ liệu lưu tại tệp văn bản `RinKey_ChinhTa2Tu.txt` chuẩn UTF-8).

---

## 5. Gõ tắt thông minh & Gõ tắt từ xa (`Ctrl + Shift + M`)

- **Bảng gõ tắt (`RinKey_GoTat.txt`)**: Hỗ trợ văn bản nhiều dòng, tự động khớp kiểu chữ (`ko → không`, `Ko → Không`, `KO → KHÔNG`) và hỗ trợ cả chữ số, dấu gạch chéo hoặc ký hiệu (`k/c → kết cấu`, `m2 → m²`, `đ/c → địa chỉ`).
- **Gõ tắt từ xa (`Ctrl + Shift + M`)**: Khi điều khiển máy khác qua **Remote Desktop (RDP), UltraViewer, AnyDesk, TeamViewer**, nhấn `Ctrl + Shift + M` để mở hộp nổi, gõ từ viết tắt (có gợi ý tức thì) rồi nhấn `Enter` — RinKey sẽ gửi văn bản qua Clipboard hoặc phím ổn định sang máy từ xa.

---

## 6. Bộ phím tắt mặc định (Tùy biến tự do trong tab Phím tắt)

| Tổ hợp phím | Chức năng |
| :--- | :--- |
| **`Ctrl + Shift`** | Chuyển nhanh chế độ gõ `Vie (V) ↔ Eng (E)` trên mọi ứng dụng |
| **`Alt + Z`** | Khôi phục dấu khi quên bật Tiếng Việt (`Eng → Vie`) & chuyển nhanh `Vie ↔ Eng` |
| **`Ctrl + Space`** | Áp dụng nhanh gợi ý sửa cụm từ 2–4 từ đang gạch chân |
| **`Ctrl + Shift + Space`** | Phục hồi từ đang gõ về nguyên gốc các phím vừa bấm |
| **`Ctrl + Shift + F9`** | Chuyển mã & đổi Font ngay tại chỗ cho vùng văn bản đang bôi đen |
| **`Ctrl + Shift + M`** | Mở hộp Gõ tắt từ xa (Remote Shortcut) cho RDP / AnyDesk / UltraViewer |
| **`Shift + Alt`** | Chuyển đổi cơ chế gõ `Hook ↔ IME` |
| **`Ctrl + Shift + Alt + F1 / F2`** | Bật Tiếng Việt (`F1`) / Chuyển Tiếng Anh (`F2`) |
| **`Ctrl + Shift + Alt + F3 / F4`** | Chuyển nhanh bảng mã Unicode (`F3`) / Bảng mã phụ (`F4`, mặc định TCVN3) |
| **`Ctrl + Shift + Alt + F5 / F6`** | Mở Cài đặt (`F5`) / Mở Công cụ chuyển mã (`F6`) |
| **`Ctrl + Shift + Alt + F7`** | Chuyển mã nhanh nội dung trong Clipboard |
| **`Ctrl + Shift + Alt + F8 / F9`** | Mở Bảng gõ tắt (`F8`) / Bật tắt Gõ tắt (`F9`) |
| **`Ctrl + Shift + Alt + F11`** | Bật / Tắt quy tắc ứng dụng đặc biệt |
| **`Ctrl + Shift + Alt + F12`** | Làm mới (Reset) bộ lọc bàn phím ngay lập tức |

---

## 7. Tự nhận diện Font Office / CAD & Công cụ Chuyển mã RTF

- **AutoCAD, ZWCAD, MicroStation V7/SE/V8/V8i/CE & Microsoft Office**: Bật nhận diện Font tự động trong tab *📐 CAD / MicroStation* để RinKey tự đọc font đang đặt con trỏ (`.Vn* → TCVN3`, `VNI-* → VNI Windows`, `Times New Roman / Arial → Unicode`) và đổi bảng mã tương ứng.
- **Chuyển mã giữ nguyên định dạng RTF & Tự đổi Font**:
  1. Bôi đen đoạn văn bản trong Word (kể cả văn bản trộn lẫn nhiều font `.VnTime`, `VNI-Times`, `Arial`).
  2. Nhấn **`Ctrl + Shift + F9`** để chuyển ngay tại chỗ (hoặc `Ctrl + C` rồi nhấn `Ctrl + Shift + Alt + F7`).
  3. RinKey tự động nhận diện bảng mã theo từng vùng font `\fN` và từng từ, chuyển sang bảng mã đích, tự đổi tên font (`.VnTime → Times New Roman`) và giữ nguyên toàn bộ in đậm, nghiêng, màu chữ, bảng biểu!
  4. Có thể bật thêm **Kết hợp Bỏ dấu Tiếng Việt** hoặc dùng các nút đổi `CHỮ HOA / chữ thường / Hoa đầu câu / Hoa Đầu Mỗi Từ`.

---

## 8. Trình quản lý Font chữ & Tải Google Fonts

Trong tab **🔤 Quản lý Font**:
- Tìm kiếm nhanh toàn bộ font đã cài trên Windows theo tên hoặc bảng mã (`Unicode`, `TCVN3`, `VNI`).
- **Cài đặt hàng loạt** nhiều tệp `.ttf, .otf, .ttc` chỉ với 1 lần chọn; gỡ bỏ font an toàn (tự động khóa bảo vệ các font hệ thống thiết yếu của Windows như `Segoe UI, Arial, Times New Roman, Tahoma...`).
- Chọn và tải trực tiếp **18 bộ Google Fonts tiếng Việt** (*Be Vietnam Pro, Inter, Roboto, Montserrat, Lora, Merriweather, JetBrains Mono...*) — mỗi tệp tải về đều được kiểm tra kép **mã băm `SHA-256`** và **giấy phép mã nguồn mở (`SIL OFL` / `Apache`)** trước khi cài đặt.

---

## 9. Quy tắc theo ứng dụng & Chế độ Game

Trong tab **🎯 Ứng dụng**:
- Bật **Tự nhớ trạng thái V/E theo từng ứng dụng** và **Chế độ Game toàn màn hình** (tự bỏ qua xử lý phím trong `~5 ns` khi chơi game toàn màn hình, không bao giờ kẹt phím đè `WASD`).
- Dùng nút **🎯 Chọn cửa sổ** để thêm quy tắc riêng cho từng `.exe`: *Loại trừ (Tắt TV)*, *Luôn bật TV*, *Luôn dùng Tiếng Anh*, *Dùng bảng mã riêng*, *Dùng chế độ IME / Hook* hoặc **📋 Nhập qua Clipboard**.

---

## 10. Menu Khay hệ thống bật ngang (Flyout) & Dọn rác bản cũ trên ổ C

- **Menu con phân tầng bật ngang (Cascading Flyout)**: Nhấp chuột phải vào biểu tượng **V / E** dưới khay hệ thống và rê chuột (hoặc bấm) vào 3 nhóm *Công cụ văn bản, Font & CAD*, *Gõ tắt & Từ điển 201 cụm từ*, *Hệ thống, Giao diện & Dọn ổ C* để mở menu bật ngang gọn gàng.
- **Tự động giữ sạch ổ đĩa C**: Các bản Portable Single-File khi nâng cấp phiên bản mới thường giải nén thư viện `.NET` tạm vào `%TEMP%\.net\RinKey\<Mã_Hash>`. Từ bản **v2.8.1**, RinKey **tự động quét dọn ngầm** toàn bộ thư mục giải nén của các bản cũ ngay sau khi khởi động (hoặc bạn có thể bấm **🧹 Dọn rác bản cũ trên ổ C (.NET Temp)** trong menu khay hệ thống để kiểm tra dung lượng được giải phóng ngay lập tức).

---

## 11. Liên hệ, Lịch sử cập nhật & Ủng hộ tác giả

- Xem đầy đủ lịch sử phát triển theo thứ tự **từ cũ tới mới (`v1.0.0 → v2.8.3`)** ngay trong tab **Thông tin** hoặc tệp [`CHANGELOG.md`](CHANGELOG.md).
- **Facebook tác giả**: https://www.facebook.com/rinnpham.81/
- **Kho mã nguồn GitHub**: https://github.com/RinPT95/RinKey
- **Donate ủng hộ Cafe ☕**: Ngân hàng **MB Bank** — Số tài khoản: **`6696669669`** — Chủ TK: **Tiến Phạm**

*Copyright © Tiến Phạm — Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai.*
