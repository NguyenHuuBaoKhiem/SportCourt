# Tổng quan và Báo cáo SportCourt

## Nghiên cứu và quyết định

Ảnh tham khảo là web rạp phim, chỉ tham khảo cách phân tầng thông tin. SportCourt không có vé, bán hàng, hoàn tiền hay chi phí nên không tạo chỉ số cho các nghiệp vụ đó.

Nguồn chính: [Microsoft dashboard design](https://learn.microsoft.com/en-us/power-bi/create-reports/service-dashboards-design-tips), [EF Core efficient querying](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying), [SQL Server function mapping](https://learn.microsoft.com/en-us/ef/core/providers/sql-server/functions), [ONS principles](https://service-manual.ons.gov.uk/data-visualisation/guidance/principles).

Tổng quan ưu tiên công việc hiện tại, gọn và có đường dẫn tới đơn/báo cáo. Báo cáo cho phép lọc, xem xu hướng và tải bảng số liệu. Biểu đồ có nhãn và bảng đi kèm, không dùng chuyển động gây giật, không thêm dịch vụ hoặc thư viện trả phí.

## Quy ước số liệu

- Mọi khoảng ngày bao gồm cả hai đầu theo UTC+7; truy vấn dùng đầu ngày tới đầu ngày kế tiếp (cận trên loại trừ). Tối đa 366 ngày tính cả hai đầu.
- Tiền thực thu theo Payments.PaidAt, không theo ngày tạo/giờ chơi. Mỗi Payment chỉ đếm một lần. Cọc và phần thu còn lại cùng góp vào tiền thực thu. Không cộng VnpayPaymentAttempts vì đó là lần thử, không phải tiền nhận.
- Tiền thu từ đơn hiện đã hủy vẫn nằm trong tổng tiền thực nhận, đồng thời được tách để đối soát. Không tự gọi số này là hoàn tiền, doanh thu kế toán hoặc lợi nhuận.
- Đơn theo Bookings.CreatedAt, trạng thái là trạng thái hiện tại khi xem, không phải lịch sử sự kiện xác nhận/hủy. Schema chưa có mốc trạng thái nên không suy đoán các sự kiện này.
- Còn phải thu = max(TotalAmount - tổng Payments của đơn, 0), chỉ cho confirmed/completed được tạo trong kỳ. Khoản đã thu để tính dư nợ không bị giới hạn ngày thanh toán trong kỳ: đây là dư nợ hiện tại của nhóm đơn, không phải dư nợ tại cuối kỳ.
- Giờ sân = tổng thời lượng confirmed/completed có ngày bắt đầu chơi thuộc kỳ. Pending/cancelled không tính. Nhãn theo ngày chơi rõ ràng. Không tính tỷ lệ lấp đầy lịch sử vì schema chưa lưu lịch sử sân hoạt động/tạm dừng.
- Bộ lọc môn/sân áp dụng đồng nhất cho tiền, đơn và giờ chơi. Sân tạm ngừng vẫn được xem báo cáo lịch sử. Môn/số sân hiện tại là nhãn hiện tại, không phải ảnh chụp tên lúc đặt.
- Nhãn chờ cọc Tổng quan chỉ gồm pending trong hạn backend 20 phút. Pending quá hạn được cảnh báo chờ đồng bộ, không âm thầm sửa dữ liệu khi đọc báo cáo.
- Không có dữ liệu: hiển thị số 0, kỳ thiếu ngày có hàng 0; không chia cho 0 hoặc vẽ tỷ trọng giả.

## Kế hoạch thực hiện

1. Tạo bộ đọc báo cáo dùng chung, quy tắc ngày và mô hình dữ liệu; không đổi schema.
2. Tổng quan: tiền hôm nay, lịch hôm nay, đơn chờ cọc, sân hoạt động, cảnh báo đối soát/thu thiếu/đơn quá giờ; xu hướng thu 7/14 ngày và lịch chơi hôm nay có giới hạn hiển thị.
3. Báo cáo: ngày, kỳ nhanh, môn/sân, tổng hợp ngày/tháng; số thu, phương thức thu, trạng thái đơn, hiệu quả từng sân; xuất CSV cùng bộ lọc và bảng giải thích.
4. Kiểm thử SQL có dữ liệu riêng và dọn sau test: ngày biên UTC+7, đơn và tiền khác kỳ, nhiều khoản/đơn, callback trùng, đơn hủy có tiền, không dữ liệu, môn/sân, giới hạn ngày, CSV và auth. Rà UI, responsive, giữ chống giật.

## Giới hạn

Không thêm hoàn tiền, chi phí/lợi nhuận, OTP hoặc chat. Số liệu cập nhật khi tải/làm mới; không gọi dữ liệu này là realtime. Các truy vấn trong một lần tải có thể lệch một giao dịch nếu người khác vừa ghi tiền đồng thời; hiển thị mốc cập nhật và cho phép làm mới, không khóa giao dịch thanh toán để phục vụ dashboard.


## Kết quả triển khai và kiểm tra (03/12/2026)

Đã hoàn thành các bước trên ở branch `codex/overview-reports`. Cảnh báo Tổng quan có bộ lọc riêng để mở đúng nhóm đơn; danh sách đơn tải theo một projection thay cho truy vấn từng đơn. Biểu đồ dùng HTML/CSS/Razor, hỗ trợ bàn phím, giao diện sáng/tối và trạng thái trống; không thêm package, migration hay thay đổi chức năng giữ chỗ/thanh toán.

- Build Release: 0 lỗi, 0 cảnh báo. EF kiểm tra không có thay đổi model chờ migration.
- 38 kiểm tra analytics (gồm ngày, CSV và SQL thật): các ngày biên UTC+7 kể cả offset lưu khác nhau; nhiều khoản thu/một đơn; ngày tạo, thu và chơi khác kỳ; khoản thu trước/sau kỳ; nhóm ngày/tháng; tiền đơn hủy; sân ngừng hoạt động; bộ lọc; dư nợ hiện tại; quá hạn giữ chỗ; đường dẫn nhóm cần kiểm tra. Dữ liệu riêng nằm trong transaction và rollback sau test.
- Hồi quy: 27 kiểm tra đặt sân và 33 kiểm thử SQL, gồm tranh chấp đặt trùng, khóa giờ, giá thay đổi, thời hạn 15/20 phút, IPN hợp lệ/giả/lặp, thu đủ và hoàn thành đơn.
- 35 kiểm tra HTTP: trang và CSV yêu cầu nhân viên đăng nhập, no-store, ngày/môn/sân/nhóm sai bị chặn, CSV UTF-8/BOM và tên file/nội dung khớp bộ lọc, giữ bộ lọc cảnh báo, tài nguyên tĩnh tải được. Dùng tài khoản kiểm thử tạm đã dọn sau kiểm tra.
- Trình duyệt: bộ lọc môn/sân, kỳ nhanh, phân trang bảng, 366 ngày hợp lệ/367 ngày bị chặn, ngày kết thúc trước ngày bắt đầu, bố cục ở 1440px và 390px, sáng/tối. Không có lỗi console quan sát được. Vị trí và chiều rộng nội dung Tổng quan/Báo cáo giữ nguyên khi chuyển trang; giữ file chống giật hiện có.

## Vị trí xử lý chính

- `Services/Reports/AnalyticsReader.cs`: đọc số liệu theo phạm vi và tổng hợp tiền/đơn/giờ sân.
- `Services/Reports/OverviewReader.cs`, `BookingAttention.cs`: lịch và cảnh báo vận hành, điều kiện lọc dùng chung.
- `Services/Reports/ReportDates.cs`, `ReportCsv.cs`: biên ngày và xuất CSV.
- `Controllers/ReportsController.cs`: kiểm tra tham số, cùng bộ lọc cho trang và CSV; `[Authorize]` bảo vệ cả hai.
- `Views/AdminHome/Index.cshtml`, `Views/Reports/Index.cshtml`, `Views/Shared/_CashTrend.cshtml`: bố cục và hiển thị. `wwwroot/js/reports.js` kiểm tra form phía khách; controller vẫn kiểm tra lại ở server.
- `tests/SportCourt.Analytics.Checks`: bộ kiểm thử có thể chạy lại, xem README gốc để cấu hình kết nối cục bộ an toàn.


## Rà soát validation và thiết kế lần hai

- Form kiểm tra khi nhập, không tự đổi ngày người dùng đã chọn. Xóa ngày bắt đầu trả lại giới hạn ngày kết thúc ban đầu; chặn thiếu ngày, ngày ngược và quá 366 ngày. Khi quay về đúng bộ lọc đã áp dụng, CSV mở lại; khi thay đổi, CSV tạm vô hiệu để tránh tải nhầm kỳ cũ.
- Server kiểm tra ngày ISO có thật, giá trị trống được truyền rõ ràng, tham số lặp, ID không dương/vượt giới hạn và nhóm ngày/tháng. Cùng quy tắc cho trang/CSV. Tổng quan chỉ nhận 7 hoặc 14 ngày. Bỏ trống môn/sân trong form vẫn nghĩa là tất cả. Không cấm kỳ tương lai vì báo cáo còn có lịch chơi sắp tới.
- Số đơn hủy có tiền và số tiền của nhóm này lấy từ cùng tập kết quả; một đơn có nhiều khoản nhận qua nhiều ngày/phương thức chỉ tính một đơn. Tổng quan cũng lấy số lượng/số tiền đơn hủy từ cùng kết quả. Các phần khác vẫn là nhiều truy vấn đọc hiện tại, không tuyên bố là snapshot giao dịch đồng thời.
- Nhãn “Đơn đang giữ chỗ” bao gồm thời gian khách chờ cọc và 5 phút dự phòng xác nhận. Lịch pending hiển thị “Đang giữ chỗ”, không gọi là đang chơi. Tách rõ 6 đơn gần nhất toàn thời gian với thống kê đơn tạo trong 7/14 ngày.
- Thiết kế lại đầu trang, thẻ số liệu, bộ lọc, vùng cảnh báo và biểu đồ; có trục tiền, tổng thu/trung bình ngày, trạng thái trống, sáng/tối và bố cục điện thoại. Giữ nguyên CSS chống giật và sidebar.
- Kiểm tra lần hai: 51 analytics (unit và SQL có rollback), 57 HTTP, 27 kiểm tra đặt sân và 33 SQL hồi quy. Kiểm tra trình duyệt các trường hợp xóa/đảo ngày, 366/367 ngày, đổi môn khi đã chọn sân, khóa/mở lại CSV, desktop/mobile và sáng/tối.
