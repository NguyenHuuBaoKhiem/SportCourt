# SportCourt

Website quản lý và đặt sân bóng đá, bóng chuyền, bóng rổ, pickleball, cầu lông. Khách chọn các ô giờ cố định từ 06:00 đến 22:00 hằng ngày; hệ thống hiển thị những ô còn trống. Dự án dùng ASP.NET Core MVC (.NET 10), Razor/Bootstrap, EF Core và SQL Server Express chạy bằng Docker Compose.

## Bắt đầu

Xem [hướng dẫn cài đặt, migration và database](database/README.md). Trên máy mới cần Visual Studio Community, .NET 10 SDK và Docker Desktop. Sao chép `.env.example` và `src/SportCourt.Web/appsettings.Local.example.json` thành bản cấu hình cục bộ, khởi động SQL Server bằng `docker compose up -d`, rồi chạy `dotnet tool restore` và `dotnet ef database update --project src/SportCourt.Web/SportCourt.Web.csproj --startup-project src/SportCourt.Web/SportCourt.Web.csproj`. Mở `SportCourt.slnx` trong Visual Studio để chạy web.

## Đăng nhập nhân viên

Sau khi chạy migration, thêm mục sau vào `src/SportCourt.Web/appsettings.Local.json`. Điền tên đăng nhập và thay mật khẩu minh họa bằng mật khẩu riêng.

```json
"StaffBootstrap": {
  "UserName": "nhanvien",
  "Password": "THAY_BANG_MAT_KHAU_RIENG",
  "DisplayName": "Nhân viên SportCourt"
}
```

Chạy web với profile `http` hoặc `https` trong môi trường Development. Khi bảng `StaffUsers` trống và đã điền tên đăng nhập cùng mật khẩu, web tạo tài khoản hoạt động và lưu mật khẩu dưới dạng hash. Khi deploy trên database mới, có thể cấp `StaffBootstrap__UserName`, `StaffBootstrap__Password`, `StaffBootstrap__DisplayName` qua biến môi trường của máy chủ cho lần chạy đầu, rồi bỏ các biến này sau khi tài khoản đã tạo. Nếu bỏ trống tên hiển thị, web dùng tên đăng nhập. Các lần khởi động sau giữ nguyên tài khoản đã tạo. Sau lần khởi tạo, có thể xóa mục `StaffBootstrap` khỏi file cục bộ.

Mở [trang đăng nhập nhân viên](http://localhost:5272/StaffAuth/Login). Khi đi từ một trang quản trị, đăng nhập thành công sẽ đưa bạn về trang đó. Đăng nhập trực tiếp sẽ mở [trang Tổng quan](http://localhost:5272/AdminHome).

## Chat với nhân viên

Khách bấm **bong bóng chat** ở góc dưới trang khách; có thể kéo bằng chuột/cảm ứng và vị trí được lưu trên trình duyệt. Phím mũi tên di chuyển bong bóng, Home đưa về góc phải. Hộp chat luôn được giới hạn trong vùng nhìn thấy khi thay đổi kích thước cửa sổ. Nhân viên đăng nhập rồi vào **Tin nhắn** tại `/SupportChat` để chọn hội thoại và trả lời. Tin nhắn truyền qua SignalR, lưu trong SQL Server và có huy hiệu chưa đọc. Khi nhân viên chưa mở web, tin khách vẫn được lưu để trả lời sau; trạng thái “Đã kết nối” chỉ nói về kết nối tới máy chủ.

Sau khi lấy code có chat, chạy lại lệnh migration ở phần Bắt đầu. Migration `AddSupportChat` thêm `ChatConversations` và `ChatMessages`; `AddChatGuestContact` bổ sung thông tin liên hệ và trạng thái xử lý, nâng tổng số lên 12 bảng nghiệp vụ. Không cần khóa API hoặc dịch vụ chat trả phí. SignalR dùng thư viện đã có trong dự án.

Khách không cần tài khoản nhưng phải nhập **họ tên và số điện thoại Việt Nam hợp lệ** trước khi chat. Chỉ nhận số di động trong nước gồm đúng 10 chữ số, bắt đầu bằng 03/05/07/08/09; không nhận +84, khoảng trắng hoặc dấu phân cách. Có thể sửa thông tin liên hệ của chính hội thoại. Đây là thông tin tự cung cấp, **chưa xác minh OTP**; không dùng số điện thoại để mở hội thoại của trình duyệt khác hoặc tự ghép hồ sơ Customers. Trình duyệt giữ cookie HttpOnly được bảo vệ trong 30 ngày. Dùng lại cùng trình duyệt/cookie để mở lịch sử. Xóa cookie hoặc đổi trình duyệt sẽ tạo hội thoại khác; lịch sử cũ vẫn lưu ở phía nhân viên. Không gửi mật khẩu, thông tin thẻ hoặc khóa bí mật qua chat.

Nhân viên có thể tìm theo tên/số điện thoại, lọc chờ trả lời/chưa đọc/đã xử lý, gắn hoặc bỏ nhãn đã xử lý. Đây chỉ là nhãn nội bộ, không hiển thị cho khách và không chặn gửi/nhận tin của cả hai bên. Nhãn giữ nguyên cho đến khi nhân viên thay đổi; tin mới vẫn tăng số chưa đọc bình thường. Tên người gửi trên các tin cũ giữ nguyên khi sửa thông tin liên hệ. Bản nháp khách lưu riêng trong phiên trình duyệt tối đa 24 giờ; bản nháp nhân viên giữ khi chuyển hội thoại trong tab hiện tại. Trạng thái đã đọc đồng bộ giữa các tab.

Mỗi tin tối đa 1.000 ký tự, Enter để gửi, Shift+Enter để xuống dòng. Kết nối tự thử lại khi mạng gián đoạn; có thể tải các tin cũ theo từng trang. Huy hiệu phía nhân viên dùng trạng thái đã đọc chung cho hộp thư của các nhân viên.

Kiểm thử chat: build bộ kiểm tra trước khi bật web (`dotnet build tests/SportCourt.Chat.Checks/SportCourt.Chat.Checks.csproj -c Release`), chạy web Development trên `http://127.0.0.1:5274`, đặt `SPORTCOURT_TEST_CONNECTION` cục bộ trỏ tới database SportCourtManager tại `127.0.0.1,14333`, rồi chạy `dotnet run --no-build --project tests/SportCourt.Chat.Checks/SportCourt.Chat.Checks.csproj -c Release -- http://127.0.0.1:5274`. Bộ kiểm tra tạo tài khoản/hội thoại riêng và tự dọn các dữ liệu đó; không đưa chuỗi kết nối vào Git.

## Thanh toán cọc

Dự án dùng **VNPay Sandbox** để thử thanh toán cọc. Migration `AddVnpayDeposit` bổ sung bảng theo dõi giao dịch. Trang `/Payments`, ReturnUrl và IPN đã được triển khai; một giao dịch Sandbox thật đã được IPN xác nhận và ghi đúng một khoản cọc. QueryDR đã có mã dự phòng nhưng **chưa xác nhận hoạt động trên Sandbox** vì VNPay đang trả mã `99` cho yêu cầu thử. Trước khi deploy, dùng **ngrok Free** cung cấp URL HTTPS công khai cho callback đến web chạy cục bộ. Xem luồng, cách cấu hình và quy tắc giữ bí mật tại [database/README.md](database/README.md#kế-hoạch-thanh-toán-cọc-bằng-vnpay-sandbox).

Mọi phiên Codex làm việc với dự án phải đọc và tuân thủ [AGENTS.md](AGENTS.md). Không commit `.env`, `appsettings.Local.json` hoặc khóa VNPay.
