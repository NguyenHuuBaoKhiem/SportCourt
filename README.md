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

## Cập nhật lịch sân

SignalR cập nhật lịch trống trên trang đặt sân khi có thay đổi. Chức năng chat khách–nhân viên đã được gỡ; không còn bong bóng chat, hộp thư nhân viên hoặc API/hub chat. Các migration chat đã áp dụng được giữ cùng hai bảng lịch sử để không làm mất dữ liệu; xem `database/README.md`.

## Thanh toán cọc

Dự án dùng **VNPay Sandbox** để thử thanh toán cọc. Migration `AddVnpayDeposit` bổ sung bảng theo dõi giao dịch. Trang `/Payments`, ReturnUrl và IPN đã được triển khai; một giao dịch Sandbox thật đã được IPN xác nhận và ghi đúng một khoản cọc. QueryDR đã có mã dự phòng nhưng **chưa xác nhận hoạt động trên Sandbox** vì VNPay đang trả mã `99` cho yêu cầu thử. Trước khi deploy, dùng **ngrok Free** cung cấp URL HTTPS công khai cho callback đến web chạy cục bộ. Xem luồng, cách cấu hình và quy tắc giữ bí mật tại [database/README.md](database/README.md#kế-hoạch-thanh-toán-cọc-bằng-vnpay-sandbox).

Mọi phiên Codex làm việc với dự án phải đọc và tuân thủ [AGENTS.md](AGENTS.md). Không commit `.env`, `appsettings.Local.json` hoặc khóa VNPay.


## Tổng quan và báo cáo

- `/AdminHome`: lịch chơi và tiền đã thu hôm nay, xu hướng 7/14 ngày, các nhóm đơn cần kiểm tra. Bấm từng nhóm để mở danh sách đúng điều kiện. Số liệu cập nhật khi tải/làm mới.
- `/Reports`: lọc tối đa 366 ngày (gồm hai đầu), theo môn/sân, tổng hợp thu ngày/tháng; bảng tiền thu, phương thức, trạng thái đơn và giờ sân. `Tải CSV` xuất đúng bộ lọc đã áp dụng, UTF-8 có BOM để đọc tiếng Việt trong Excel.
- Tiền tính theo ngày nhận thu `Payments.PaidAt`, đơn theo ngày tạo, giờ sân theo ngày bắt đầu chơi, đều UTC+7. Tiền cọc nằm trong tổng thu; tiền của đơn hủy vẫn ghi nhận và được cảnh báo để đối soát. Dư nợ và trạng thái đơn là hiện tại; không phải số dư cuối kỳ hoặc lịch sử chuyển trạng thái.
- [Nghiên cứu, công thức và kế hoạch](docs/overview-reports-plan.md). Không đổi schema, không bổ sung chức năng hoàn tiền/chi phí hay khôi phục chat.
- Kiểm thử số liệu: `dotnet run --project tests/SportCourt.Analytics.Checks -c Release`. Thêm `-- --sql` và đặt biến môi trường **cục bộ phiên terminal** `SPORTCOURT_TEST_CONNECTION` trỏ tới `SportCourtManager` ở `127.0.0.1,14333` để chạy SQL. Test tạo dữ liệu riêng trong transaction rồi rollback, không xóa dữ liệu có sẵn. Không đưa connection string vào Git hoặc chia sẻ ảnh chứa mật khẩu.
