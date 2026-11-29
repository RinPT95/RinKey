# Đóng góp cho RinKey

Cảm ơn bạn đã quan tâm đóng góp cho **RinKey** — phần mềm gõ Tiếng Việt mã nguồn mở trên Windows!

## Quy trình đóng góp
1. **Fork** kho lưu trữ này trên GitHub.
2. Tạo nhánh mới cho tính năng hoặc bản vá: `git checkout -b fix/ten-tinh-nang`.
3. Chạy thử biên dịch trên Windows bằng `.NET 8.0 SDK`:
   ```bat
   dotnet build RinKey.sln -c Release
   ```
4. Tạo **Pull Request** mô tả rõ thay đổi và kết quả kiểm thử.

## Báo lỗi
Mở một **Issue** trên GitHub và đính kèm (nếu có) tệp nhật ký lỗi tại `%AppData%\RinKey\crash.log` cùng tên phần mềm bị ảnh hưởng.
