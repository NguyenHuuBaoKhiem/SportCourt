# Database và Docker cho SportCourt

Dự án dùng ASP.NET Core MVC (.NET 10), EF Core và SQL Server Express. Cách chạy thống nhất cho nhóm: **SQL Server chạy trong Docker**, website chạy bằng Visual Studio. Docker Desktop miễn phí cho mục đích học tập.

## Chạy trên máy mới

Cần cài Git, Docker Desktop (chạy Linux containers), Visual Studio Community với workload **ASP.NET and web development** và .NET 10 SDK. SSMS hữu ích để xem database nhưng không bắt buộc.

1. Clone repo và mở terminal tại thư mục có `compose.yaml`.
2. Sao chép `.env.example` thành `.env`. Thay `MSSQL_SA_PASSWORD` bằng mật khẩu mạnh của riêng máy (có chữ hoa, chữ thường, số, ký tự đặc biệt).
3. Sao chép `src/SportCourt.Web/appsettings.Local.example.json` thành `src/SportCourt.Web/appsettings.Local.json`. Thay `PUT_YOUR_ENV_PASSWORD_HERE` bằng **cùng mật khẩu** trong `.env`. Hai file thật đã được `.gitignore`, không commit lên GitHub.
4. Chạy `docker compose up -d`. Lần đầu Docker sẽ tải image SQL Server, có thể mất vài phút. Kiểm tra bằng `docker compose ps`.
5. Chạy `database/schema.sql` **một lần** trong container mới theo một trong hai cách bên dưới.
6. Mở `SportCourt.slnx` bằng Visual Studio, chọn `SportCourt.Web` làm Startup Project, bấm **F5**. Trang chủ hiện 5 môn nghĩa là EF Core kết nối được.

### Tạo database bằng SSMS

Kết nối server `127.0.0.1,14333` với **SQL Server Authentication**, user `sa`, mật khẩu trong `.env`. Nếu SSMS hỏi về chứng chỉ, chọn **Trust server certificate** cho môi trường phát triển. Mở `database/schema.sql` và bấm **Execute**.

### Tạo database không cần SSMS (PowerShell)

Chạy ở thư mục gốc repo:

```powershell
docker cp database/schema.sql sportcourt-sqlserver:/tmp/schema.sql
$dbPassword = (Get-Content .env | Where-Object { $_ -like 'MSSQL_SA_PASSWORD=*' } | Select-Object -First 1).Split('=', 2)[1]
docker exec sportcourt-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $dbPassword -C -b -i /tmp/schema.sql
```

Script tạo database `SportCourtManager`, 9 bảng và 5 môn. **Không chạy lại trên database đã có bảng.** Để kiểm tra:

```powershell
docker exec sportcourt-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $dbPassword -C -d SportCourtManager -Q "SELECT COUNT(*) AS TableCount FROM sys.tables; SELECT COUNT(*) AS SportCount FROM dbo.Sports;"
```

Kết quả mong đợi: `TableCount = 9`, `SportCount = 5`. Mỗi máy có database riêng trong Docker volume. `docker compose down` dừng container nhưng giữ dữ liệu; tránh `docker compose down -v` vì lệnh đó xóa volume và dữ liệu.

## Kết nối EF Core

Project dùng gói `Microsoft.EntityFrameworkCore.SqlServer`. `Program.cs` đọc `ConnectionStrings:SportCourt` từ `appsettings.Local.json` trong môi trường Development; biến môi trường có thể ghi đè nếu cần. Cấu hình Docker mẫu:

```json
{
  "ConnectionStrings": {
    "SportCourt": "Server=127.0.0.1,14333;Database=SportCourtManager;User Id=sa;Password=YOUR_LOCAL_PASSWORD;Encrypt=True;TrustServerCertificate=True;"
  }
}
```

Không commit mật khẩu thật. Khi làm việc sau này, nên dùng tài khoản SQL riêng cho ứng dụng thay vì `sa`; cấu hình `sa` hiện chỉ để khởi tạo và demo cục bộ.

Nếu không dùng Docker, vẫn có thể chạy `schema.sql` trên SQL Server Express cài trực tiếp và đặt connection string riêng trong `appsettings.Local.json`, ví dụ `Server=.\\SQLEXPRESS;Database=SportCourtManager;Trusted_Connection=True;TrustServerCertificate=True;`.

## Quy tắc schema

Nguồn tạo schema ban đầu là `database/schema.sql`. Không dùng `Database.EnsureCreated()` và không chạy migration tạo lại 9 bảng. Khi cần đổi schema, một người phụ trách tạo baseline migration và các migration tiếp theo.

`Courts.HourlyRate` là giá hiện tại; `Bookings.TotalAmount` lưu giá đã chốt. `Bookings.BookingCode` phải khó đoán và khách tra cứu bằng mã này cùng số điện thoại. Một đơn có thể có nhiều khoản thu; code phải chặn thu vượt tổng tiền. `StaffUsers.PasswordHash` chỉ lưu mật khẩu đã băm. Dùng `DateTimeOffset` cho thời gian, `decimal` cho tiền. Khi đặt/đổi giờ hoặc khóa lịch, dùng transaction `Serializable` để kiểm tra sân active và khoảng giờ không giao đơn chưa hủy hoặc lịch khóa: `existing.StartsAt < requested.EndsAt && existing.EndsAt > requested.StartsAt`.


## Nâng cấp database đã tạo trước khi có 2 bảng mới

Nếu database hiện có 7 bảng, chạy `database/upgrade_002.sql` một lần trong SSMS hoặc chép vào container rồi chạy sqlcmd. Script tạo `CourtOpeningHours` (giờ mở cửa theo từng ngày, 0 = Chủ nhật, 6 = thứ bảy) và `CourtImages` (nhiều ảnh cho một sân). Giờ mở cửa lưu bằng `time`, không có múi giờ; ứng dụng diễn giải theo giờ địa phương của sân. Mỗi sân có tối đa một khung mở cửa mỗi ngày. Ngày không có bản ghi được xem là đóng cửa. Các sân cũ chưa có lịch mở cửa nên người phụ trách sân cần nhập lịch trước khi bật đặt sân cho khách.
