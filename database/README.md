# Database SportCourt

Dự án dùng SQL Server Express trong Docker và Entity Framework Core Migrations. **Migrations là nguồn cập nhật schema từ bây giờ.** Migration đầu tiên tạo 9 bảng và seed 5 môn thể thao: bóng đá, bóng chuyền, bóng rổ, pickleball, cầu lông.

## Chạy trên máy mới

Cài Docker Desktop (Linux containers), Visual Studio Community với workload **ASP.NET and web development**, và .NET 10 SDK. Clone repo rồi mở terminal tại thư mục gốc.

1. Sao chép `.env.example` thành `.env`; đặt mật khẩu mạnh cho `MSSQL_SA_PASSWORD`.
2. Sao chép `src/SportCourt.Web/appsettings.Local.example.json` thành `src/SportCourt.Web/appsettings.Local.json`; điền cùng mật khẩu. Hai file thật được Git bỏ qua.
3. Chạy `docker compose up -d` và đợi SQL Server sẵn sàng (`docker compose ps`).
4. Chạy `dotnet tool restore`.
5. Chạy `dotnet ef database update --project src/SportCourt.Web/SportCourt.Web.csproj --startup-project src/SportCourt.Web/SportCourt.Web.csproj`. EF sẽ tạo database `SportCourtManager`, 9 bảng, lịch sử migration và seed 5 môn.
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
