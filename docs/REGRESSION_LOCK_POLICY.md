# Chính sách Khóa Hồi Quy & Bảo Vệ Phần Đã Sửa (RinKey Regression-Lock Policy)

> **Quy tắc bắt buộc cho mọi lần chỉnh sửa, nâng cấp và đóng gói từ v2.8.6 trở đi:**
> 1. **KHÔNG ĐỤNG TỚI** các mô-đun và tính năng đã kiểm thử đạt chuẩn dưới đây trừ khi người dùng yêu cầu sửa đích danh chính mô-đun đó.
> 2. **KHÔNG SỬA LẠI / KHÔNG LÀM LẶP LỖI** bất kỳ lỗi nào đã được khắc phục ở các phiên bản trước.
> 3. **BẮT BUỘC CHẠY CỔNG KIỂM TRA TỰ ĐỘNG** (`python3 scripts/verify_scripts_and_locks.py` + `RinKey.exe --selftest --silent`) trước mọi lần commit và đóng gói.

---

## 1. Danh mục các mô-đun đã khóa ổn định (DO NOT TOUCH UNLESS EXPLICITLY REQUESTED)

| Nhóm chức năng | Tệp khóa bảo vệ | Lỗi đã fix dứt điểm — Cấm lặp lại |
|---|---|---|
| **Lõi gõ thuần Tiếng Việt 100%** | `src/RinKey/Core/VietnameseEngine.cs`<br>`macos/Sources/VietnameseEngine.swift` | - Cụm nguyên âm mở thuần Việt (`IsValidOpenMultiVowelNucleus` / `isValidOpenMultiVowelNucleus`): giữ 100% vần Việt (`quỵu`, `giữa`, `giũa`...) và tự khôi phục từ tiếng Anh (`dead`, `near`, `your`, `dies`, `boys`, `keys`, `dues`, `duos`).<br>- Chữ viết tắt `QĐ` / gõ nhanh tự do không biến thành `QDD`.<br>- Cân bằng 100% Windows ↔ macOS. |
| **Đồng bộ chuyển App / Trình duyệt 0ms & Chat** | `src/RinKey/Core/KeyboardHookService.cs`<br>`src/RinKey/Interop/NativeMethods.cs` | - Nhận diện tức thì 0ms ngay khi bấm chuột sang Chrome/Zalo/App (`ResolveActivatableClickedWindow`, `GA_ROOTOWNER`, lọc `WS_EX_NOACTIVATE`/`WS_DISABLED`, bù viền `IsZoomed`).<br>- Thoát trạng thái Omnibox khi nhấn `Tab`/`Esc`, reset title sync khi chuyển tab (`Ctrl+Tab`, `Ctrl+1..9`).<br>- Tự khôi phục URL/email/từ tiếng Anh trước dấu câu (`windows.com`, `teams.microsoft.com`, `user@gmail.com`).<br>- Không bao giờ tự dán/chèn tên đoạn chat vào ô nhắn tin Zalo/Messenger. |
| **Nhận diện & tự cài Font bản vẽ CAD** | `src/RinKey/Core/CadFontAnalyzer.cs` *(và dịch vụ CAD font liên quan)* | - Tự quét file CAD nhận diện font thiếu tiếng Việt, đề xuất tải & tự động cài vào máy/phần mềm CAD. |
| **Giao diện WPF & Hiệu ứng Zoom** | `src/RinKey/UI/MainWindow.xaml`<br>`src/RinKey/UI/TrayPopupWindow.xaml` | - Chữ `RinKey` hiển thị đầy đủ đẹp ở mọi kích thước (thu nhỏ, bình thường, phóng to).<br>- Ẩn Open Source / Mã nguồn mở / thông tin cơ quan cũ; mục cập nhật gọn `Cập nhật phần mềm`; bỏ dòng `Hook. rawinput 0ms`; canh giữa thẳng hàng; hiệu ứng phóng to / thu nhỏ mượt. |
| **Bộ cài đặt Windows 1-Click & Ký số** | `installer/RinKey_Setup.iss`<br>`.github/workflows/build-release.yml` | - **BẮT BUỘC** `PrivilegesRequiredOverridesAllowed=commandline` và `DisableWelcomePage=yes` (cấm để `dialog` gây hiện hộp thoại *Select Setup Install Mode*).<br>- **BẮT BUỘC** lưu `RinKey_Setup.iss` dạng **UTF-8 with BOM + CRLF**.<br>- Tự chứa `.NET 8`, tự cài VC++/UCRT an toàn khi offline; tích hợp ký số Authenticode SHA-256 (`#ifdef MySignTool`). |
| **Smart Portable Bootstrapper (Win32 C++)** | `src/Bootstrapper/RinKeyPortableBootstrapper.cpp`<br>`src/Bootstrapper/RinKeyVersion.h`<br>`src/Bootstrapper/RinKeyPortableBootstrapper.rc`<br>`src/Bootstrapper/bootstrapper.manifest` | - Không phụ thuộc `.NET` hay DLL ngoài (chỉ import 7 DLL lõi Windows), biên dịch `-Wall -Wextra -Werror` không cảnh báo.<br>- Tự tải & cài `.NET 8 Desktop Runtime` trên máy trắng rồi chạy lõi nhúng. |
| **Script cài môi trường & Build Windows** | `scripts/ensure_prerequisites.ps1`<br>`scripts/sync_version.ps1`<br>`build_portable.bat`, `build_installer.bat`, `build_all.bat`, `CAI_DAT_MOI_TRUONG_MAY_MOI.bat`, `RUN_TEST_1CLICK.bat`, `PUSH_TO_GITHUB_1CLICK.bat`, `scripts/push_to_github.bat` | - **CẤM TUYỆT ĐỐI** dùng `(if ...)` / `(for ...)` / `(switch ...)` bên trong biểu thức/mảng PowerShell (`CommandAst` lỗi `The term 'if' is not recognized` trên PowerShell 5.1!).<br>- Các file `.ps1` và `.bat` ưu tiên **thuần ASCII + CRLF**, luôn dùng đường dẫn tương đối sau `pushd "%~dp0"` để chạy ổn định trong thư mục chứa dấu tiếng Việt (`phần mềm`), khoảng trắng và dấu ngoặc ` (1)`.<br>- Không đặt `%PATH%` bên trong khối `for (...)` của `.bat`. |

---

## 2. Quy trình kiểm tra bắt buộc trước khi đóng gói
1. Chạy `python3 scripts/verify_scripts_and_locks.py` — phải báo `ALL REGRESSION LOCKS PASSED`.
2. Chạy `RinKey.exe --selftest --silent` — phải đạt **100% PASS (452/452+)** và **0 crash log**.
3. Chỉ thay đổi đúng file liên quan tới yêu cầu mới; kiểm tra `git diff --stat` để xác nhận không sửa lan sang các mô-đun đã khóa.
