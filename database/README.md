# Database SportCourt

Dự án dùng SQL Server Express trong Docker và Entity Framework Core Migrations. **Migrations là nguồn cập nhật schema từ bây giờ.** Migration đầu tiên tạo 9 bảng và seed 5 môn; migration `AddVnpayDeposit` bổ sung bảng thứ 10 để theo dõi các lần thử thanh toán cọc; `AddSupportChat` thêm 2 bảng chat. Hiện có 12 bảng nghiệp vụ, ngoài bảng lịch sử migration. Năm môn gồm bóng đá, bóng chuyền, bóng rổ, pickleball, cầu lông.

## Chạy trên máy mới

Cài Docker Desktop (Linux containers), Visual Studio Community với workload **ASP.NET and web development**, và .NET 10 SDK. Clone repo rồi mở terminal tại thư mục gốc.

1. Sao chép `.env.example` thành `.env`; đặt mật khẩu mạnh cho `MSSQL_SA_PASSWORD`.
2. Sao chép `src/SportCourt.Web/appsettings.Local.example.json` thành `src/SportCourt.Web/appsettings.Local.json`; điền cùng mật khẩu. Hai file thật được Git bỏ qua.
3. Chạy `docker compose up -d` và đợi SQL Server sẵn sàng (`docker compose ps`).
4. Chạy `dotnet tool restore`.
5. Chạy `dotnet ef database update --project src/SportCourt.Web/SportCourt.Web.csproj --startup-project src/SportCourt.Web/SportCourt.Web.csproj`. EF sẽ tạo database `SportCourtManager`, 12 bảng nghiệp vụ, lịch sử migration và seed 5 môn.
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

`Courts.HourlyRate` là giá hiện tại; `Bookings.TotalAmount` lưu giá đã chốt. Khách tra cứu danh sách đơn bằng số điện thoại. Lệnh thanh toán vẫn dùng mã đơn và số điện thoại để chọn đúng đơn. Mật khẩu nhân viên chỉ lưu dạng hash. Dùng `DateTimeOffset` cho thời gian, `decimal` cho tiền. Khi đặt hoặc đổi giờ, dùng transaction `Serializable` để kiểm tra sân hoạt động, lịch khóa và đơn chưa hủy; hai khoảng giao nhau khi `existing.StartsAt < requested.EndsAt && existing.EndsAt > requested.StartsAt`. Lịch cố định 06:00–22:00 hằng ngày chia thành ô 1 giờ cho mọi sân. Khi tạo sân, hệ thống tạo dữ liệu `CourtOpeningHours` mặc định; không có màn hình để nhân viên tạo/sửa lịch mở cửa. Khách được chọn nhiều ô liên tiếp. Chỉ các ô có đơn hiệu lực hoặc `CourtBlocks` mới không thể đặt.

## Kế hoạch thanh toán cọc bằng VNPay Sandbox

Đã triển khai trang `/Payments`, mã gọi VNPay Sandbox và các callback. `Payments` ghi khoản tiền đã nhận; `VnpayPaymentAttempts` lưu từng lần thử với `TxnRef` duy nhất, số tiền cọc, trạng thái, mã phản hồi và liên kết tùy chọn tới khoản tiền đã ghi nhận. Không lưu dữ liệu thẻ. Quy ước bản demo: cọc bằng `Ceiling(Bookings.TotalAmount * 0.30)` VND và khách có 15 phút thanh toán kể từ `Bookings.CreatedAt`; backend giữ ô 20 phút để chờ IPN. Web kiểm tra đơn quá hạn mỗi 30 giây.

Luồng hiện tại: tạo đơn `pending`, khách bấm Thanh toán cọc và hệ thống tạo lần thử cọc; chuyển khách tới VNPay Sandbox; VNPay đưa trình duyệt về `/Payments/VnpayReturn` và gọi `/Payments/VnpayIpn` tới máy chủ. Máy chủ kiểm tra chữ ký, `TxnRef`, số tiền, trạng thái; chỉ IPN hợp lệ mới ghi `Payments` với `Method = vnpay` và xác nhận đơn trong transaction. Callback lặp không ghi thêm tiền; thất bại hoặc quá 20 phút thì hủy đơn chờ và nhả ô. Thanh toán thành công đến muộn được ghi nhận để đối soát, nhưng đơn đã hủy không được tự xác nhận lại. ReturnUrl chỉ hiển thị trạng thái đã lưu.

### Chạy thử callback trước khi deploy

1. Tạo tài khoản VNPay Sandbox và tài khoản ngrok Free. Lấy `TmnCode` và `HashSecret` từ VNPay; giữ trong `appsettings.Local.json` hoặc .NET User Secrets, không commit lên Git. Điền `Vnpay:TmnCode`, `Vnpay:HashSecret`, `Vnpay:ReturnUrl` và `Vnpay:QueryIpAddress` theo file mẫu. `QueryIpAddress` là IP công khai của máy chủ gửi yêu cầu QueryDR, không phải `127.0.0.1`.
2. Chạy web bằng profile HTTP tại `http://localhost:5272`. Sau khi cài ngrok và cấu hình authtoken trên **máy cá nhân**, chạy `ngrok http 5272`. Ngrok cung cấp một địa chỉ HTTPS công khai dạng `https://<ten>.ngrok-free.app` trên gói Free.
3. Đặt `Vnpay:ReturnUrl = <PublicBaseUrl>/Payments/VnpayReturn` trong cấu hình cục bộ. Đăng nhập VNPayGW SIT Testing và cấu hình IPN URL của đúng TMN Code là `<PublicBaseUrl>/Payments/VnpayIpn`.
4. Tạo thanh toán thử, kiểm tra cả trả về trình duyệt và IPN. Đổi `PublicBaseUrl` và cấu hình IPN nếu địa chỉ ngrok thay đổi. Giữ web và ngrok cùng chạy trong lúc thử.

QueryDR chỉ là đường đối soát dự phòng. Mã tạo yêu cầu và kiểm tra chữ ký đã có, nhưng VNPay Sandbox hiện trả `vnp_ResponseCode=99` trong các lần thử với giao dịch đã thanh toán; không coi QueryDR là đã kiểm chứng. Nếu gặp trường hợp này, giữ nguyên dữ liệu thanh toán và đối chiếu với VNPay. Khi triển khai trên máy khác hoặc domain khác, cập nhật `QueryIpAddress` theo IP công khai của máy chủ gửi API.

VNPay Sandbox chỉ dành cho giao dịch thử nghiệm. Ngrok Free có giới hạn sử dụng; khi triển khai thật cần domain HTTPS và thông tin merchant production riêng. Không dùng ngrok như hạ tầng production.

## Cập nhật quản lý số sân và tra cứu đơn

Chạy lại lệnh EF database update khi lấy code mới. Các migration AddFootballCourtType, AddCourtNumbers và NumberCourtsByType thêm loại sân bóng đá và đánh số sân liên tiếp theo từng môn, riêng bóng đá theo loại 5, 7, 11 người. ID sân và khóa ngoại của đơn vẫn giữ nguyên. Sân bóng đá cũ chưa có loại vẫn hiển thị là chưa phân loại trong trang quản lý để nhân viên chọn loại phù hợp khi sửa.

Khách có 15 phút để bắt đầu và hoàn tất thao tác thanh toán. Trong 5 phút dự phòng tiếp theo, web khóa nút bắt đầu cọc mới và tiếp tục giữ ô để xử lý phản hồi IPN. Hết 20 phút, đơn chưa thu cọc sẽ được hủy trong lần quét kế tiếp. Thời điểm hết hạn gửi đến trang VNPay theo mốc 15 phút, còn ExpiresAt của lần thử lưu mốc 20 phút để xác thực phản hồi.

Bộ kiểm tra SQL chạy bằng lệnh dotnet run --project tests/SportCourt.Bookings.Checks/SportCourt.Bookings.Checks.csproj -c Release -- --sql khi biến môi trường SPORTCOURT_TEST_CONNECTION trỏ tới SportCourtManager tại 127.0.0.1,14333. Các ca tạo dữ liệu giả lập có đánh dấu riêng và dọn dữ liệu đó sau khi chạy. Chuỗi kết nối chỉ đặt cục bộ.

## Lịch sử chat khách–nhân viên

Migration `AddSupportChat` chỉ thêm hai bảng và các chỉ mục, không thay đổi dữ liệu đặt sân hay thanh toán. Máy đã có database chỉ cần chạy `dotnet ef database update` như trên.

- `ChatConversations`: ID hội thoại GUID, `GuestName`, `GuestPhone`, thời điểm tạo/cập nhật, mốc tin đã đọc chung cho nhân viên và mốc đã đọc của khách; `ResolvedAt` và FK tùy chọn `ResolvedByStaffUserId` ghi lần đánh dấu xử lý. Có chỉ mục số điện thoại, ràng buộc cặp tên/số điện thoại và cặp thời điểm/người xử lý.
- `ChatMessages`: nội dung, thời gian gửi, tên người gửi được chốt khi gửi, `ConversationId`, `ClientMessageId` và `StaffUserId` tùy chọn. `StaffUserId` rỗng là tin khách; có giá trị là tin nhân viên.
- `ChatConversations` 1:N `ChatMessages`; `StaffUsers` 1:N `ChatMessages`. FK nhân viên không cascade delete. Khóa duy nhất `(ConversationId, ClientMessageId)` ngăn lưu trùng khi gửi lại; chỉ mục `(ConversationId, Id)` phục vụ tải lịch sử.

Hội thoại được tạo khi khách gửi form liên hệ hợp lệ, không tạo hàng dữ liệu chỉ vì mở web. Hộp thư nhân viên chỉ liệt kê hội thoại đã có ít nhất một tin, tránh hồ sơ trống làm rối danh sách. Hội thoại không gắn bắt buộc vào Customers hay Bookings, vì khách có thể hỏi trước khi đặt sân. Cookie có chữ ký bảo vệ xác định quyền xem của khách; phía nhân viên phải đăng nhập. Tin được commit trước khi phát sự kiện SignalR để lần tải lại lấy đúng dữ liệu đã lưu. Trạng thái đọc của nhân viên dùng chung cho hộp thư, không phải mốc riêng của từng tài khoản.

Migration `AddChatGuestContact` bổ sung cột, FK và check constraint, vẫn giữ 12 bảng nghiệp vụ. Các hội thoại cũ được giữ nguyên; tên/số điện thoại có thể null để tương thích dữ liệu cũ, nhưng khách bắt buộc hoàn tất form trước lần gửi tiếp theo. Không xóa lịch sử hoặc tự suy đoán thông tin liên hệ.

Số điện thoại không phải khóa duy nhất hay bằng chứng sở hữu hội thoại. Hai trình duyệt nhập cùng số vẫn có ID và lịch sử tách biệt, vì hệ thống chưa xác minh OTP. Sửa thông tin liên hệ không đổi Customers/Bookings hoặc tên người gửi đã lưu trên tin cũ. Gửi tin và gắn/bỏ nhãn dùng cùng khóa transaction theo hội thoại để xử lý thao tác đồng thời. `ResolvedAt`/`ResolvedByStaffUserId` chỉ lưu nhãn nội bộ cho nhân viên, không khóa gửi/nhận tin và không xuất hiện trong API phiên khách. Tin mới và retry không tự đổi nhãn; số chưa đọc vẫn được tính độc lập. Không cần migration vì cấu trúc bảng không thay đổi.

Migration `RestrictChatPhoneToTenDigits` siết check constraint của số điện thoại chat: đúng 10 chữ số ASCII và bắt đầu bằng 03/05/07/08/09. Form và backend không chuyển đổi +84 hay bỏ dấu phân cách. Migration không sửa số điện thoại đã lưu; kiểm tra dữ liệu hiện tại trước khi áp dụng. Cột vẫn giữ kích thước tương thích, nhưng ràng buộc chỉ cho lưu số đáp ứng quy tắc mới.
