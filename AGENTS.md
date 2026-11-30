# Hướng dẫn cho Codex: SportCourt

## Mục tiêu
Ứng dụng quản lý sân bóng đá, bóng chuyền, bóng rổ, pickleball và cầu lông. Có trang khách xem sân, đặt sân, tra cứu đơn; trang nhân viên quản lý sân, khách, đơn, thanh toán và thống kê. Giữ phạm vi vừa đủ cho dự án vài ngày.

## Công nghệ
- ASP.NET Core MVC, C#, .NET 10, Visual Studio Community.
- Razor Views và Bootstrap cho giao diện.
- SQL Server Express trong Docker. EF Core Migrations là nguồn cập nhật schema; cách chạy và kết nối tại `database/README.md`.
- Entity Framework Core với `Microsoft.EntityFrameworkCore.SqlServer`.
- Thanh toán cọc dự kiến dùng VNPay Sandbox; ngrok gói miễn phí tạo HTTPS công khai để thử ReturnUrl/IPN trước khi triển khai. Không lưu khóa bí mật trong Git.
- Chỉ dùng công cụ và thư viện miễn phí; không thêm dịch vụ trả phí.

## Database và nghiệp vụ
- 12 bảng: `Sports`, `Courts`, `Customers`, `StaffUsers`, `Bookings`, `Payments`, `CourtBlocks`, `CourtOpeningHours`, `CourtImages`, `VnpayPaymentAttempts`, `ChatConversations`, `ChatMessages`.
- `Courts.HourlyRate` là giá hiện tại; `Bookings.TotalAmount` là giá đã chốt. Dùng `decimal` cho tiền, `DateTimeOffset` cho thời gian.
- Lịch đặt sân cố định cho mọi sân: 06:00–22:00 hằng ngày, các ô 1 giờ. Khách chọn một hoặc nhiều ô liền nhau; nhân viên không tạo/sửa lịch mở cửa hay tạo từng ô giờ. `CourtOpeningHours` chỉ lưu dữ liệu mặc định do hệ thống tạo khi thêm sân. `CourtBlocks` dùng để tạm khóa ô khi bảo trì.
- Đơn `cancelled` không chiếm lịch. Khi đặt hoặc đổi giờ, dùng transaction Serializable để kiểm tra trùng `Bookings` và `CourtBlocks`; kiểm tra sân active.
- Quy ước bản demo: giá sân là số nguyên VND lớn hơn 0; cọc bằng `Ceiling(Bookings.TotalAmount * 0.30)` VND; khách có 15 phút thanh toán, backend giữ ô 20 phút để chờ IPN kể từ `Bookings.CreatedAt`. Đơn `pending` thành `confirmed` sau IPN VNPay hợp lệ và ghi `Payment`; IPN thất bại hoặc hết hạn chuyển `cancelled`; nhân viên chuyển `confirmed` thành `completed` sau giờ chơi và khi đã thu đủ. `VnpayPaymentAttempts.Status` dùng `pending`, `succeeded`, `failed`, `expired`.
- ReturnUrl chỉ hiển thị kết quả từ database; IPN đã kiểm tra chữ ký/mã/số tiền mới được ghi thu. IPN lặp không tạo `Payment` trùng. Nếu thanh toán thành công đến sau khi ô đã nhả vì hết hạn, ghi tiền thực nhận để đối soát nhưng không tự xác nhận lại đơn đã hủy.
- Khách tra cứu danh sách đơn bằng số điện thoại. Mã đơn và số điện thoại xác định đơn khi bắt đầu cọc. Mật khẩu nhân viên phải băm, không lưu mật khẩu thuần.
- Chat khách–nhân viên dùng SignalR và lưu SQL qua `ChatConversations`/`ChatMessages` (migration `AddSupportChat`). Khách chỉ xem/gửi trong hội thoại lấy từ cookie HttpOnly được Data Protection bảo vệ; không nhận ID hội thoại do khách tùy chọn. Hộp thư và trả lời yêu cầu tài khoản nhân viên hoạt động. Khách phải điền họ tên và số điện thoại di động trong nước gồm đúng 10 chữ số (03/05/07/08/09), không nhận +84 hay dấu phân cách, trước khi gửi; đây là thông tin chưa xác minh, không dùng số điện thoại để cấp quyền xem lịch sử hoặc tự ghép/ghi đè Customers. Migration `AddChatGuestContact` thêm thông tin liên hệ, dấu xử lý và FK nhân viên. Đã xử lý chỉ là nhãn nội bộ, không trả về giao diện/API phiên khách, không khóa chat và không tự đổi khi có tin mới; chỉ nhân viên gắn/bỏ nhãn. Tin mới vẫn được nhận và tính chưa đọc bình thường. Giới hạn 1.000 ký tự/tin, hiển thị bằng textContent và dùng ClientMessageId chống gửi trùng.
- Chỉ một người được sửa model/DbContext và tạo migration chung từ `main` mới nhất. Migration `InitialCreate` tạo 9 bảng và seed 5 môn; migration `AddVnpayDeposit` bổ sung bảng giao dịch cọc trên máy mới. Database cũ tạo bằng `schema.sql` phải chạy `database/baseline_existing.sql` trước khi dùng `dotnet ef database update`. Không để các branch tự tạo migration song song.

## Chia việc và branch
| Branch | Phạm vi sở hữu |
| --- | --- |
| `feature/venues` | Quản lý sân, môn, tạm khóa ô giờ; trang khách xem/lọc/chi tiết sân |
| `feature/bookings` | Hiển thị ô giờ cố định còn trống, form đặt sân của khách, quản lý đơn nhân viên |
| `feature/customers` | Quản lý khách, trang khách tra cứu đơn, đăng nhập nhân viên và tổng quan quản trị |
| `feature/payments-reports` | Thanh toán cọc VNPay Sandbox, thu phần còn lại và báo cáo |

Mỗi người làm giao diện, controller và xử lý dữ liệu của phần mình. Tránh cùng sửa layout, route, cấu hình và schema. Không tự push hoặc merge `main` khi chưa được yêu cầu.

## Giới hạn phạm vi thao tác
- Chỉ đọc, tạo, sửa, xóa và chạy lệnh trong thư mục gốc của repo SportCourt (`D:\UTC2\Lap_trinh_Web\SportCourtManager\SportCourt`) và các thư mục con của nó. Không thao tác với dự án khác, thư mục cha hoặc file cá nhân bên ngoài repo.
- Trước khi dùng đường dẫn tuyệt đối, di chuyển file hoặc xóa đệ quy, xác minh đường dẫn đích thực tế vẫn nằm trong repo. Không đi theo liên kết hoặc junction dẫn ra ngoài repo.
- Với Docker, chỉ thao tác các tài nguyên thuộc `compose.yaml` của SportCourt: service `sqlserver`, container `sportcourt-sqlserver`, network và volume do Compose của repo này tạo. Chỉ thao tác database `SportCourtManager` trong container đó.
- Không chạy lệnh Docker có phạm vi toàn máy như `docker system prune`, `docker volume prune`, hoặc dừng/xóa container, image, network, volume của dự án khác. Không đổi cấu hình Docker toàn máy.
- Không cài phần mềm, thay đổi dịch vụ hệ thống, biến môi trường toàn máy hoặc cấu hình Git toàn cục. Chỉ thao tác ngoài phạm vi repo SportCourt và Docker của dự án khi người dùng **ra lệnh rõ ràng** cho đúng hành động và tài nguyên đó; không suy ra quyền này từ yêu cầu chung. Nếu chưa có lệnh rõ ràng, dừng và trình bày đường dẫn/tài nguyên cần dùng để người dùng quyết định.
- Khi kiểm tra Git, chỉ dùng repo SportCourt và remote của repo này. Không đọc hoặc sửa repo khác. Các file chứa mật khẩu như `.env` và `appsettings.Local.json` chỉ dùng cục bộ, không in nội dung hoặc đưa vào commit.

## Quy trình làm việc với Codex
1. Khi người dùng giao việc trong SportCourt, coi đó là quyền thực hiện các bước thông thường cần để hoàn thành việc đó trong repo và Docker của dự án: đọc, thêm/sửa file, sinh mã, format, cài gói phụ thuộc miễn phí cho project, build, chạy test, chạy web và kiểm tra database. Không hỏi lại cho từng file hoặc từng lệnh; thông báo ngắn kế hoạch rồi tự làm.
2. Có thể tạo và áp dụng migration **không làm mất dữ liệu** trên database phát triển SportCourtManager khi cần cho nhiệm vụ đã giao. Trước khi sửa schema chung, kiểm tra quy tắc chỉ một người phụ trách migration và tránh xung đột với branch khác.
3. Có thể tạo branch và commit thay đổi của nhiệm vụ trong repo SportCourt sau khi kiểm tra. Chỉ push, merge vào main, xóa branch, viết lên dịch vụ bên ngoài hoặc công bố kết quả khi người dùng yêu cầu rõ.
4. Chỉ hỏi trước những việc quan trọng: xóa/ghi đè dữ liệu hoặc volume; migration phá hủy dữ liệu; reset/force push; thao tác ngoài repo hoặc Docker của dự án; dùng dịch vụ có phí; đưa bí mật hoặc dữ liệu riêng tư ra ngoài. Nêu rõ tác động và chờ đồng ý cho đúng hành động đó.
5. Nếu cần thông tin mà repo và môi trường không có, hỏi ngắn gọn; tiếp tục phần độc lập trong khi chờ. Không hỏi lại quyền đã được người dùng cấp trong cuộc trò chuyện.
6. Sau khi làm, báo file đã thay đổi, cách đã kiểm tra và điểm còn thiếu. Tuân thủ mọi yêu cầu phê duyệt bắt buộc của môi trường chạy; tài liệu này không tự cấp quyền vượt qua sandbox hoặc chính sách hệ thống.
