# Hướng dẫn loại bỏ vĩnh viễn cảnh báo Windows Defender SmartScreen ("Unknown publisher")

Khi tải một tệp `.exe` chưa được **ký số Authenticode** từ Internet, hệ điều hành Windows 10/11 sẽ mặc định bật màn hình xanh **Microsoft Defender SmartScreen — Windows protected your PC (`Publisher: Unknown publisher`)**.

Không có bất kỳ mã lệnh hợp lệ nào có thể "tự vượt qua" SmartScreen từ bên trong file `.exe` chưa ký (mọi hành vi cố can thiệp Windows Defender sẽ khiến phần mềm bị đánh dấu nhầm là mã độc). Cách **chính thống duy nhất** được Microsoft công nhận để người dùng cài RinKey hoàn toàn bình thường mà **không bao giờ thấy màn hình xanh SmartScreen** gồm 3 con đường sau:

---

## Cách 1: Ký số Authenticode tự động qua GitHub Actions (Triệt để 100% — Đã tích hợp sẵn!)

Luồng CI/CD `.github/workflows/build-release.yml` đã tích hợp sẵn công cụ ký số `signtool.exe` (SHA-256 + RFC 3161 DigiCert Timestamp) cho toàn bộ `RinKey.exe`, `RinKey_Setup_2.8.7.exe`, `RinKey_Setup_2.8.7_x86.exe` và `RinKey_Portable_2.8.7.exe`.

Bạn có thể lấy chứng chỉ ký số hợp lệ theo một trong các nguồn sau:
1. **Miễn phí cho dự án GitHub công khai:** Đăng ký **SignPath Foundation** (`https://signpath.org`) — cấp chứng chỉ Authenticode tin cậy miễn phí cho các dự án mã nguồn mở trên GitHub.
2. **Chi phí thấp chính chủ Microsoft:** Đăng ký **Microsoft Trusted Signing** (`https://azure.microsoft.com/products/trusted-signing`, từ ~\$9.99/tháng) — hiển thị trực tiếp tên nhà phát hành **Tiến Phạm** và đạt độ tin cậy SmartScreen ngay lập tức.
3. **Chứng chỉ `.pfx` (DigiCert / Sectigo / SSL.com):** Chuyển file `.pfx` sang Base64 và thêm 2 biến bảo mật vào **GitHub → Repository Settings → Secrets and variables → Actions**:
   - `WINDOWS_CERT_PFX_BASE64`: nội dung chuỗi Base64 của file `.pfx`
   - `WINDOWS_CERT_PASSWORD`: mật khẩu của file `.pfx`

Ngay lần push tag tiếp theo, GitHub Actions sẽ tự động ký số toàn bộ bộ cài!

---

## Cách 2: Gửi xác minh miễn phí lên Microsoft Security Intelligence (WDSI)

Mỗi khi phát hành bản mới chưa ký số, bạn có thể nộp trực tiếp tệp `RinKey_Setup_2.8.7.exe` tại cổng chính thức của Microsoft:
- Truy cập: `https://www.microsoft.com/en-us/wdsi/filesubmission`
- Chọn **Software developer** → tải lên `RinKey_Setup_2.8.7.exe` → chọn **"Incorrectly detected / Unrecognized safe software"** → gửi.
- Microsoft thường duyệt và cấp độ tin cậy SmartScreen trong vòng **24–48 giờ** hoàn toàn miễn phí.

---

## Cách 3: Phân phối qua Windows Package Manager (`winget`) hoặc Microsoft Store

Khi đưa gói `RinKey_Setup_2.8.7.exe` lên kho chính thức `microsoft/winget-pkgs` (miễn phí), người dùng trên mọi máy Windows 10/11 mới chỉ cần chạy 1 lệnh `winget install TienPham.RinKey` — Microsoft tự xác thực chữ ký băm SHA-256 và cài đặt trực tiếp không qua cảnh báo trình duyệt.
