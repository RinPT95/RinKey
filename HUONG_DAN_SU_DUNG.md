# Hướng dẫn sử dụng RinKey v2.6.0

RinKey là bộ gõ Tiếng Việt miễn phí, mã nguồn mở cho **Windows 10/11 (64-bit)** và **macOS 10.15+ (Intel & Apple Silicon)**.

---

## 1. Cài đặt

### Windows
- **Bộ cài đặt** `RinKey_Setup_2.6.0.exe`: chạy và bấm *Next* đến hết. Bộ cài tự đóng bản RinKey cũ đang chạy (kể cả khi đang chạy quyền Admin) rồi thay thế.
- **Bản Portable** `RinKey_Portable_2.6.0_win-x64.zip`: giải nén ra một thư mục cố định (ví dụ `D:\Apps\RinKey`) rồi chạy `RinKey.exe`. Không cần cài .NET.
- Nếu Windows SmartScreen cảnh báo, bấm **More info → Run anyway** (phần mềm mã nguồn mở chưa ký số thương mại).

### macOS
1. Mở `RinKey_macOS_Universal_2.6.0.dmg`, kéo `RinKey.app` vào thư mục **Applications**.
2. Nếu macOS báo chưa xác minh nhà phát triển: chuột phải vào `RinKey.app` → **Open**, hoặc chạy trong Terminal:
   ```bash
   xattr -cr /Applications/RinKey.app
   ```
3. Mở RinKey → bấm **Cấp quyền Trợ năng** → bật công tắc **RinKey** trong *System Settings → Privacy & Security → Accessibility*. RinKey tự kích hoạt ngay sau khi bật quyền, không cần mở lại.

### Nâng cấp từ bản cũ
Cài đè trực tiếp. Cấu hình cũ được giữ nguyên:
- Windows: `%AppData%\RinKey\settings.json` (có bản sao lưu tự động `settings.json.bak`).
- macOS: lưu trong `UserDefaults` của ứng dụng.

---

## 2. Biểu tượng trạng thái

| Biểu tượng | Ý nghĩa |
|---|---|
| **V** nền xanh lá (`#16A34A`) | Đang gõ **Tiếng Việt** |
| **E** nền đỏ (`#DC2626`) | Đang gõ **Tiếng Anh** |

- **Windows**: biểu tượng nằm ở khay hệ thống (góc phải thanh Taskbar). **Bấm 1 lần** để chuyển V ↔ E, **nháy đúp** để mở cửa sổ cài đặt, **chuột phải** để mở menu nhanh (kiểu gõ, bảng mã, thoát...).
- **macOS**: biểu tượng nằm trên thanh Menu Bar. Bấm vào để mở menu.

---

## 3. Gõ Tiếng Việt

### Telex (mặc định)

| Phím | Kết quả | Ví dụ |
|---|---|---|
| `aa` `ee` `oo` | â ê ô | `vieet` → viêt |
| `aw` `ow` `uw` | ă ơ ư | `tuw` → tư |
| `w` đứng riêng | ư | `w` → ư |
| `[` / `]` | ơ / ư | `t[s` → tớ, `n][cs` → nước |
| `dd` | đ | `ddi` → đi |
| `s` `f` `r` `x` `j` | sắc, huyền, hỏi, ngã, nặng | `vieetj` → việt |
| `z` | xoá dấu | `bans` + `z` → ban |

**Gõ dấu tự do ở cuối từ** (bật *Đặt dấu tự do* trong tab Gõ phím):
`suawr` → sửa · `nuwocs` → nước · `dduwocj` → được · `nguwoif` → người · `trwongf` → trường · `giwx` → giữ · `giwongf` → giường.

**Gõ đúp để lấy lại ký tự gốc**: `ww` → w · `aaa` → aa · `ddd` → dd · `ass` → as · `[[` → [ · `]]` → ].

### VNI
Số `1`–`5` là dấu (sắc, huyền, hỏi, ngã, nặng), `6` là mũ (â ê ô), `7` là móc (ơ ư), `8` là trăng (ă), `9` là đ. Ví dụ: `duong729` → đường, `sua73` → sửa.

### VIQR
`'` sắc, `` ` `` huyền, `?` hỏi, `~` ngã, `.` nặng, `^` mũ, `+` móc, `(` trăng, `dd` đ. Ví dụ: `Vie^.t` → Việt, `a(` → ă.

### Tính năng thông minh
- **Kiểm tra chính tả**: không bỏ dấu nhầm vào tiếng Anh và code. Khi bấm Space/Tab/Enter, từ không hợp lệ tiếng Việt được tự trả về đúng phím đã gõ (`win`, `law`, `teams`, `coins`...).
- **Bảo vệ code**: `arr[0]`, `list[i]` giữ nguyên dấu ngoặc vuông.
- **Bỏ dấu cho từ đã gõ trước đó**: đưa con trỏ (chuột, phím mũi tên hoặc Backspace) về ngay sau một từ cũ rồi gõ phím dấu để thêm/đổi dấu.
- **Đặt dấu kiểu mới / kiểu cũ**: `hoà`, `thuỷ` (mới) hoặc `hòa`, `thủy` (cũ).

---

## 4. Phím tắt (Windows — mặc định)

| Phím tắt | Chức năng |
|---|---|
| `Ctrl + Shift` | Chuyển nhanh Tiếng Việt ↔ Tiếng Anh |
| `Ctrl + Space` | Trả từ đang gõ về đúng chuỗi phím gốc |
| `Shift + Alt` | Đổi cơ chế gõ (Hook ↔ IME) |
| `Ctrl + Shift + Alt + F1` | Bật Tiếng Việt |
| `Ctrl + Shift + Alt + F2` | Bật Tiếng Anh |
| `Ctrl + Shift + Alt + F3` | Chuyển nhanh bảng mã Unicode |
| `Ctrl + Shift + Alt + F4` | Chuyển nhanh bảng mã phụ (mặc định TCVN3) |
| `Ctrl + Shift + Alt + F5` | Mở cửa sổ cài đặt |
| `Ctrl + Shift + Alt + F6` | Mở công cụ Chuyển mã |
| `Ctrl + Shift + Alt + F7` | Chuyển mã nội dung Clipboard |
| `Ctrl + Shift + Alt + F8` | Mở bảng Gõ tắt |
| `Ctrl + Shift + Alt + F9` | Bật/tắt Gõ tắt |
| `Ctrl + Shift + Alt + F11` | Bật/tắt chế độ ứng dụng đặc biệt |
| `Ctrl + Shift + Alt + F12` / `Space` | Khởi động lại bộ gõ (khi bị kẹt phím) |

Tất cả phím tắt đều đổi được trong tab **Phím tắt**. Trong game hoặc ứng dụng thuộc danh sách *Loại trừ*, `Ctrl + Shift` bị khoá để không bật nhầm Tiếng Việt khi chơi.

**macOS**: chọn phím chuyển V ↔ E trong tab *Phím tắt & Hệ thống* (`Control + Shift`, `Option + Z`, `Control + Space`, `Command + Shift`). Nhấn `Esc` để trả từ đang gõ về phím gốc.

---

## 5. Các tab trong cửa sổ cài đặt (Windows)

| Tab | Dùng để |
|---|---|
| ⌨ **Gõ phím** | Chọn kiểu gõ, bảng mã, bật/tắt chính tả, dấu tự do, dấu kiểu mới, tự viết hoa đầu câu, sửa phím gõ riêng |
| ⚡ **Phím tắt** | Đổi phím chuyển V/E và các phím chức năng F1–F12 |
| 📝 **Gõ tắt** | Thêm/sửa/xoá từ viết tắt, tìm kiếm, bật/tắt từng mục, nạp/xuất file |
| 🎯 **Ứng dụng** | Đặt quy tắc riêng cho từng phần mềm (tự tắt Tiếng Việt, dùng bảng mã riêng), tự nhớ V/E theo ứng dụng |
| 📐 **CAD / MicroStation** | Cấu hình gõ trong AutoCAD, MicroStation (V7/SE/V8/V8i/CE) và phần mềm địa chính |
| 🔄 **Chuyển mã** | Chuyển văn bản giữa Unicode, TCVN3, VNI... (giữ định dạng Word) |
| ⚙ **Hệ thống** | Khởi động cùng Windows, âm thanh khi chuyển V/E, giao diện Sáng/Tối, ngôn ngữ, tự kiểm thử, kiểm tra cập nhật |
| ⓘ **Thông tin** | Phiên bản, lịch sử cập nhật, liên hệ và Donate |

Nút **☀ / 🌙** trên thanh tiêu đề đổi nhanh giao diện Sáng/Tối. Cửa sổ có thể kéo giãn hoặc nháy đúp thanh tiêu đề để phóng to.

---

## 6. Gõ tắt (Macro)

1. Mở tab **Gõ tắt**, bật **Cho phép gõ tắt**.
2. Nhập *Từ viết tắt* (ví dụ `vn`) và *Nội dung* (ví dụ `Việt Nam`), bấm **Thêm**.
3. Khi gõ `vn` rồi bấm Space, RinKey thay bằng `Việt Nam`.

Chữ hoa được tự khớp: `vn` → Việt Nam, `Vn` → Việt Nam, `VN` → VIỆT NAM.
Dùng **Nạp từ file...** / **Xuất ra file...** để sao lưu hoặc chuyển bảng gõ tắt sang máy khác.

---

## 7. Gõ trong AutoCAD / MicroStation

1. Mở tab **CAD / MicroStation**, bật chế độ CAD.
2. Để **Tự động nhận diện**: RinKey đọc font đang dùng trong bản vẽ (`.Vn*` → TCVN3, `VNI-*` → VNI, Arial/Times → Unicode) và gõ đúng bảng mã.
3. Với MicroStation V8 (2004 / XM), chọn chế độ **MicroStation V8 (Bản vẽ V8)** nếu cần.

Chữ được đưa vào CAD bằng Clipboard theo một lần dán duy nhất nên không nháy chữ và không bị xoá kép.

---

## 8. Chuyển mã văn bản

**Cách nhanh (Clipboard):**
1. Bôi đen và copy (`Ctrl + C`) đoạn văn bản cần chuyển.
2. Nhấn `Ctrl + Shift + Alt + F7` (hoặc dùng nút trong tab Chuyển mã).
3. Dán (`Ctrl + V`) vào nơi cần dùng.

**Trong tab Chuyển mã:** chọn bảng mã *Nguồn* và *Đích* (nút ⇄ để đảo chiều), dán văn bản vào ô, bấm chuyển. Định dạng RTF của Word (font, màu, kiểu chữ) được giữ nguyên.

---

## 9. Xử lý sự cố

| Hiện tượng | Cách xử lý |
|---|---|
| Không gõ được dấu trong một phần mềm chạy quyền Admin | Chạy RinKey bằng quyền Admin, hoặc bật *Khởi động cùng Windows* trong tab Hệ thống (tự chạy với quyền cao nhất qua Task Scheduler) |
| Bị kẹt phím, gõ ra ký tự lạ | Nhấn `Ctrl + Shift + Alt + F12` để khởi động lại bộ gõ |
| Thanh địa chỉ trình duyệt / Excel bị lặp chữ | Bật *Sửa lỗi gợi ý thanh địa chỉ Chrome / Edge / Brave / Firefox / Arc* trong tab Gõ phím |
| Game bị bật Tiếng Việt khi bấm `Ctrl + Shift` | Thêm file `.exe` của game vào tab **Ứng dụng** với hành động *Tự tắt Tiếng Việt* |
| macOS không gõ được dấu | Kiểm tra quyền Accessibility; nếu đã bật mà vẫn lỗi, tắt rồi bật lại công tắc RinKey hoặc bấm *Khởi động lại bộ lọc phím* |
| Muốn kiểm tra bộ gõ hoạt động đúng | Bấm **Tự kiểm thử** trong tab Hệ thống (Windows 154 ca, macOS 130+ ca) |

Nhật ký lỗi trên Windows: `%AppData%\RinKey\crash.log` (tự giới hạn 512 KB). Gửi file này khi báo lỗi tại https://github.com/RinPT95/RinKey/issues.

---

## 10. Liên hệ & Ủng hộ

- Facebook: https://www.facebook.com/rinnpham.81/
- GitHub: https://github.com/RinPT95/RinKey
- Donate: **MB Bank** — STK `6696669669` — **Tiến Phạm**

Copyright © Tiến Phạm - Ban Quản lý dự án đầu tư xây dựng công trình Nông nghiệp TP. Đồng Nai
