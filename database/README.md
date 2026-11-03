# Database SportCourt

Dùng SQL Server Express cục bộ, ASP.NET Core MVC (.NET 10) và EF Core. File `schema.sql` là T-SQL cho SQL Server 2019+.

## Tạo database trong SSMS

Kết nối `.\SQLEXPRESS` bằng Windows Authentication, mở `database/schema.sql`, bấm **Execute**. Chỉ chạy trên database **mới, trống** vì script tạo 7 bảng và 5 môn thể thao; không chạy lại trên database đã có bảng.

Có thể chạy từ thư mục gốc repo:

```powershell
sqlcmd -S '.\SQLEXPRESS' -E -C -b -i database\schema.sql
```

`-C` tin cậy chứng chỉ SQL Server cục bộ cho môi trường phát triển. Kiểm tra:

```sql
USE SportCourtManager;
SELECT Code, Name FROM dbo.Sports;
SELECT name FROM sys.tables ORDER BY name;
```

## Kết nối từ EF Core

Cài NuGet `Microsoft.EntityFrameworkCore.SqlServer`. Chuỗi kết nối mẫu:

```json
{
  "ConnectionStrings": {
    "SportCourt": "Server=.\\SQLEXPRESS;Database=SportCourtManager;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

Trong `Program.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
builder.Services.AddDbContext<SportCourtDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("SportCourt")));
```

`SportCourtDbContext` sẽ được tạo khi dựng khung ASP.NET Core MVC. Ánh xạ các model tới `dbo.Sports`, `dbo.Courts`, `dbo.Customers`, `dbo.StaffUsers`, `dbo.Bookings`, `dbo.Payments`, `dbo.CourtBlocks`. Chuỗi trên dùng tài khoản Windows hiện tại; mỗi thành viên cần SQL Server cục bộ và quyền truy cập database. Không commit mật khẩu thật.

**Nguồn tạo schema ban đầu là `schema.sql`.** Khi thêm EF Core, không chạy migration tạo lại 7 bảng trên database đã có. Nếu muốn dùng migrations cho thay đổi về sau, tạo baseline phù hợp với schema hiện tại và giao một người quản lý migrations.

## Quy tắc nghiệp vụ

- `Courts.HourlyRate` là giá hiện tại. `Bookings.TotalAmount` lưu giá đã chốt khi khách đặt.
- `Bookings.BookingCode` là mã duy nhất để tra cứu cùng số điện thoại khách. Tạo mã khó đoán; không dùng `Id` tuần tự làm mã tra cứu.
- Trạng thái đơn: `pending`, `confirmed`, `completed`, `cancelled`. Đơn hủy không chiếm lịch.
- Một đơn có thể có nhiều khoản thu. Còn nợ = `TotalAmount - SUM(Payments.Amount)`; code phải chặn thu vượt tổng tiền.
- `StaffUsers.PasswordHash` chỉ lưu mật khẩu được băm bằng ASP.NET Core PasswordHasher hoặc Identity; script không tạo tài khoản mặc định.
- C# dùng `DateTimeOffset` cho thời gian, `decimal` cho tiền. Khoảng đặt dùng `[StartsAt, EndsAt)`; hai lượt nối tiếp nhau được phép.
- SQL Server không có ràng buộc EXCLUDE như PostgreSQL. Người làm đặt sân phải dùng transaction `Serializable` để kiểm tra sân active, đơn chưa hủy và lịch khóa sân trước khi lưu. Điều kiện giao nhau: `existing.StartsAt < requested.EndsAt && existing.EndsAt > requested.StartsAt`. Áp dụng quy tắc tương tự khi thêm lịch khóa sân.

