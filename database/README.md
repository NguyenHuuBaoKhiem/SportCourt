# Database SportCourt

Dự án dùng SQL Server Express trong Docker và Entity Framework Core Migrations. **Migrations là nguồn cập nhật schema từ bây giờ.** Migration đầu tiên tạo 9 bảng và seed 5 môn; migration `AddVnpayDeposit` bổ sung bảng thứ 10 để theo dõi các lần thử thanh toán cọc thể thao: bóng đá, bóng chuyền, bóng rổ, pickleball, cầu lông.

## Chạy trên máy mới

Cài Docker Desktop (Linux containers), Visual Studio Community với workload **ASP.NET and web development**, và .NET 10 SDK. Clone repo rồi mở terminal tại thư mục gốc.

1. Sao chép `.env.example` thành `.env`; đặt mật khẩu mạnh cho `MSSQL_SA_PASSWORD`.
2. Sao chép `src/SportCourt.Web/appsettings.Local.example.json` thành `src/SportCourt.Web/appsettings.Local.json`; điền cùng mật khẩu. Hai file thật được Git bỏ qua.
3. Chạy `docker compose up -d` và đợi SQL Server sẵn sàng (`docker compose ps`).
4. Chạy `dotnet tool restore`.
5. Chạy `dotnet ef database update --project src/SportCourt.Web/SportCourt.Web.csproj --startup-project src/SportCourt.Web/SportCourt.Web.csproj`. EF sẽ tạo database `SportCourtManager`, 10 bảng, lịch sử migration và seed 5 môn.
6. Mở `SportCourt.slnx` trong Visual Studio, chọn `SportCourt.Web` làm Startup Project và bấm F5. Trang chủ hiện 5 môn là kết nối hoạt động.

Có thể chạy web từ terminal bằng `dotnet run --project src/SportCourt.Web/SportCourt.Web.csproj`. Nếu Visual Studio báo chưa kết nối được, kiểm tra Docker đang chạy, cổng `127.0.0.1,14333` và mật khẩu trong hai file cục bộ. Không commit mật khẩu.

## Máy đã có database từ schema.sql

Database đã tạo từ `database/schema.sql` và `database/upgrade_002.sql` có sẵn 9 bảng. **Không chạy trực tiếp migration InitialCreate lên database này** vì sẽ tạo trùng bảng. Chạy `database/baseline_existing.sql` một lần trong SSMS hoặc trong container để kiểm tra schema và đánh dấu migration đầu tiên, rồi chạy `dotnet ef database update`.

Ví dụ PowerShell tại thư mục gốc repo:

```powershell
docker cp database/baseline_existing.sql sportcourt-sqlserver:/tmp/baseline_existing.sql
$dbPassword = (Get-Content .env | Where-Object { $_ -like 'MSSQL_SA_PASSWORD=*' } | Select-Object -First 1).Split('=', 2)[1]
docker exec sportcourt-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $dbPassword -C -b -i /tmp/baseline_existing.sql
dotnet ef database update --project src/SportCourt.Web/SportCourt.Web.csproj --startup-project src/SportCourt.Web/SportCourt.Web.csproj
```

`schema.sql` và `upgrade_002.sql` được giữ để tham khảo hoặc nâng cấp máy cũ; máy mới chỉ dùng migrations. Không dùng `Database.EnsureCreated()`. `docker compose down` giữ dữ liệu; tránh `docker compose down -v` vì xóa volume database.

## Quy trình khi cần thêm bảng/cột

**Một người phụ trách database** sửa model và `SportCourtDbContext`, rồi tạo migration từ `main` mới nhất:

```powershell
dotnet tool restore
dotnet ef migrations add TenThayDoi --project src/SportCourt.Web/SportCourt.Web.csproj --startup-project src/SportCourt.Web/SportCourt.Web.csproj --output-dir Data/Migrations
dotnet ef database update --project src/SportCourt.Web/SportCourt.Web.csproj --startup-project src/SportCourt.Web/SportCourt.Web.csproj
dotnet build SportCourt.slnx
```

Review migration trước khi commit, nhất là thao tác xóa/đổi tên cột. Commit cả model, DbContext, migration và snapshot. Thành viên khác pull code rồi chạy `dotnet tool restore` và `dotnet ef database update`. Không để nhiều branch tự tạo migration cùng lúc.

Seed 5 môn hiện nằm trong `InitialCreate` với ID cố định 1–5; EF chỉ áp dụng một lần theo lịch sử migration, không thêm trùng khi chạy `database update` nhiều lần. Dữ liệu mẫu sân/khách chưa được seed để mỗi người tự nhập trong môi trường phát triển.

## Quy tắc dữ liệu

`Courts.HourlyRate` là giá hiện tại; `Bookings.TotalAmount` lưu giá đã chốt. Khách tra cứu bằng `BookingCode` và số điện thoại. Mật khẩu nhân viên chỉ lưu dạng hash. Dùng `DateTimeOffset` cho thời gian, `decimal` cho tiền. Khi đặt hoặc đổi giờ, dùng transaction `Serializable` để kiểm tra sân hoạt động, lịch khóa và đơn chưa hủy; hai khoảng giao nhau khi `existing.StartsAt < requested.EndsAt && existing.EndsAt > requested.StartsAt`. Ngày không có `CourtOpeningHours` được xem là đóng cửa.

## Kế hoạch thanh toán cọc bằng VNPay Sandbox

Đã chuẩn bị database, **chưa triển khai mã gọi VNPay hoặc callback**. `Payments` ghi khoản tiền đã nhận; `VnpayPaymentAttempts` lưu từng lần thử với `TxnRef` duy nhất, số tiền cọc, trạng thái, mã phản hồi và liên kết tùy chọn tới khoản tiền đã ghi nhận. Không lưu dữ liệu thẻ. Chính sách số tiền cọc và thời hạn giữ chỗ sẽ được chốt khi làm chức năng đặt sân.

Luồng dự kiến: tạo đơn `pending` và lần thử cọc; chuyển khách tới VNPay Sandbox; VNPay đưa trình duyệt về `ReturnUrl` và gọi IPN tới máy chủ. Máy chủ kiểm tra chữ ký, `TxnRef`, số tiền, trạng thái; chỉ IPN hợp lệ mới ghi `Payments` với `Method = vnpay` và xác nhận đơn trong transaction. Callback lặp phải xử lý idempotent; thất bại hoặc quá hạn thì hủy đơn chờ và nhả lịch. `ReturnUrl` chỉ hiển thị kết quả cho khách, không tự xác nhận thanh toán.

### Chạy thử callback trước khi deploy

1. Tạo tài khoản VNPay Sandbox và tài khoản ngrok Free. Lấy `TmnCode` và `HashSecret` từ VNPay; giữ trong cấu hình cục bộ hoặc .NET User Secrets, không commit lên Git.
2. Chạy web bằng profile HTTP tại `http://localhost:5272`. Sau khi cài ngrok và cấu hình authtoken trên **máy cá nhân**, chạy `ngrok http 5272`. Ngrok cung cấp một địa chỉ HTTPS công khai dạng `https://<ten>.ngrok-free.app` trên gói Free.
3. Đặt `PublicBaseUrl` bằng địa chỉ HTTPS này; cấu hình `ReturnUrl = <PublicBaseUrl>/payments/vnpay/return` và IPN URL `= <PublicBaseUrl>/payments/vnpay/ipn` trong cấu hình sandbox theo hướng dẫn VNPay. Hai route này là thiết kế dự kiến, chưa có trong web.
4. Tạo thanh toán thử, kiểm tra cả trả về trình duyệt và IPN. Đổi `PublicBaseUrl` và cấu hình IPN nếu địa chỉ ngrok thay đổi. Giữ web và ngrok cùng chạy trong lúc thử.

VNPay Sandbox chỉ dành cho giao dịch thử nghiệm. Ngrok Free có giới hạn sử dụng; khi triển khai thật cần domain HTTPS và thông tin merchant production riêng. Không dùng ngrok như hạ tầng production.
