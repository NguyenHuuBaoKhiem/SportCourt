# Hướng dẫn cho Codex: SportCourt

## Mục tiêu
Ứng dụng quản lý sân bóng đá, bóng chuyền, bóng rổ, pickleball và cầu lông. Có trang khách xem sân, đặt sân, tra cứu đơn; trang nhân viên quản lý sân, khách, đơn, thanh toán và thống kê. Giữ phạm vi vừa đủ cho dự án vài ngày.

## Công nghệ
- ASP.NET Core MVC, C#, .NET 10, Visual Studio Community.
- Razor Views và Bootstrap cho giao diện.
- SQL Server Express cục bộ. Schema ban đầu tại `database/schema.sql`; cách chạy và kết nối tại `database/README.md`.
- Entity Framework Core với `Microsoft.EntityFrameworkCore.SqlServer`.
- Chỉ dùng công cụ và thư viện miễn phí; không thêm dịch vụ trả phí.

## Database và nghiệp vụ
- 7 bảng: `Sports`, `Courts`, `Customers`, `StaffUsers`, `Bookings`, `Payments`, `CourtBlocks`.
- `Courts.HourlyRate` là giá hiện tại; `Bookings.TotalAmount` là giá đã chốt. Dùng `decimal` cho tiền, `DateTimeOffset` cho thời gian.
- Đơn `cancelled` không chiếm lịch. Khi đặt hoặc đổi giờ, dùng transaction Serializable để kiểm tra trùng `Bookings` và `CourtBlocks`; kiểm tra sân active.
- Khách tra cứu đơn bằng `BookingCode` và số điện thoại. Mật khẩu nhân viên phải băm, không lưu mật khẩu thuần.
- Chỉ một người được sửa model/DbContext và tạo migration chung. Không chạy migration tạo lại các bảng đã tạo bằng `schema.sql`.

## Chia việc và branch
| Branch | Phạm vi sở hữu |
| --- | --- |
| `feature/venues` | Quản lý sân, môn, khóa lịch; trang khách xem/lọc/chi tiết sân |
| `feature/bookings` | Lịch trống, form đặt sân của khách, quản lý đơn nhân viên |
| `feature/customers` | Quản lý khách và trang khách tra cứu đơn |
| `feature/payments-reports` | Thanh toán, báo cáo và đăng nhập nhân viên |

Mỗi người làm giao diện, controller và xử lý dữ liệu của phần mình. Tránh cùng sửa layout, route, cấu hình và schema. Không tự push hoặc merge `main` khi chưa được yêu cầu.

## Quy trình làm việc bắt buộc với Codex
1. Đầu tiên đọc mã nguồn, tài liệu và trạng thái Git cần thiết. Thao tác chỉ đọc được làm ngay.
2. Trước bất kỳ thao tác **thêm, sửa hoặc xóa** file/thư mục, trình bày kế hoạch ngắn cho người dùng: mục đích, đường dẫn dự kiến bị tác động, nội dung thay đổi và cách kiểm tra.
3. **Chờ người dùng đồng ý rõ ràng** rồi mới thực hiện. Yêu cầu làm tính năng chung chung không phải sự đồng ý cho mọi thay đổi file. Nếu phát sinh file ngoài danh sách đã duyệt, hỏi lại.
4. Không tự chạy lệnh tạo/sửa/xóa file, lệnh sinh mã, migration, format tự ghi hoặc thao tác Git làm thay đổi branch/commit khi chưa được duyệt. Sửa `AGENTS.md` và schema cũng theo quy tắc này.
5. Sau khi được duyệt, chỉ thao tác trong phạm vi đã duyệt; kiểm tra và báo file đã thay đổi, cách kiểm tra, điểm còn thiếu. Không tự push hoặc merge nếu người dùng chưa yêu cầu rõ.
6. Nếu người dùng từ chối hoặc chưa trả lời, dừng thao tác ghi và tiếp tục phân tích hoặc đề xuất bằng văn bản.

