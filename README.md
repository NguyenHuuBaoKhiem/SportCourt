# SportCourt

Website quản lý và đặt sân bóng đá, bóng chuyền, bóng rổ, pickleball, cầu lông. Dự án dùng ASP.NET Core MVC (.NET 10), Razor/Bootstrap, EF Core và SQL Server Express chạy bằng Docker Compose.

## Bắt đầu

Xem [hướng dẫn cài đặt, migration và database](database/README.md). Trên máy mới cần Visual Studio Community, .NET 10 SDK và Docker Desktop. Sao chép `.env.example` và `src/SportCourt.Web/appsettings.Local.example.json` thành bản cấu hình cục bộ, khởi động SQL Server bằng `docker compose up -d`, rồi chạy `dotnet tool restore` và `dotnet ef database update --project src/SportCourt.Web/SportCourt.Web.csproj --startup-project src/SportCourt.Web/SportCourt.Web.csproj`. Mở `SportCourt.slnx` trong Visual Studio để chạy web.

## Thanh toán cọc

Dự án chốt **VNPay Sandbox** để thử thanh toán cọc. Migration `AddVnpayDeposit` đã bổ sung bảng theo dõi giao dịch. Mã gọi VNPay và endpoint ReturnUrl/IPN **chưa được triển khai**. Trước khi deploy, dự kiến dùng **ngrok Free** cung cấp URL HTTPS công khai cho callback đến web chạy cục bộ. Xem luồng, cách cấu hình thử và quy tắc giữ bí mật tại [database/README.md](database/README.md#kế-hoạch-thanh-toán-cọc-bằng-vnpay-sandbox).

Mọi phiên Codex làm việc với dự án phải đọc và tuân thủ [AGENTS.md](AGENTS.md). Không commit `.env`, `appsettings.Local.json` hoặc khóa VNPay.
