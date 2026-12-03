# Hoàn thiện Tổng quan và Báo cáo: số liệu thực, validation, giao diện và CSV

## Vấn đề và kết quả

Tổng quan cũ chủ yếu đếm đơn theo ngày tạo; Báo cáo mới có các tổng số đơn/tiền và bộ lọc ngày cơ bản. PR này đưa hai trang về cùng quy ước số liệu từ SQL Server, phân biệt ngày tạo đơn, ngày chơi và ngày nhận tiền. Nhân viên xem việc cần xử lý tại `/AdminHome`, phân tích theo kỳ/môn/sân và xuất số liệu tại `/Reports`.

Hai trang đọc bảng nghiệp vụ, không dùng số cố định để dựng biểu đồ. Dữ liệu demo chỉ được thêm thủ công vào database cục bộ bằng công cụ có giới hạn đích; không tự sinh khi mở web.

## Tổng quan `/AdminHome`

- Tiền đã thu hôm nay, số đơn có lịch chơi hôm nay, tổng giờ sân, đơn đang giữ chỗ và sân active.
- Xu hướng thu 7/14 ngày, tổng trong kỳ và trung bình mỗi ngày.
- Nhóm cần kiểm tra: đơn confirmed hết giờ còn thiếu tiền; đủ tiền nhưng chưa completed; đơn cancelled có tiền; pending quá hạn giữ chỗ chưa có cọc.
- Mỗi cảnh báo mở danh sách đúng điều kiện; bộ lọc dùng chung logic với dashboard. Danh sách đơn dùng projection theo lô thay cho truy vấn từng đơn.
- Lịch hôm nay ưu tiên phiên đang/sắp chơi, tối đa 8 dòng; đơn giữ chỗ được ghi đúng nhãn. Tách 6 đơn gần nhất toàn thời gian khỏi thống kê đơn tạo theo kỳ.
- Nút báo cáo mang đúng khoảng ngày của biểu đồ. Nhãn breadcrumb Quản trị không tự điều hướng về Tổng quan.

## Báo cáo `/Reports`

- Bộ lọc ngày bao gồm hai đầu, kỳ nhanh, môn/sân và tổng hợp ngày/tháng.
- Thẻ tiền thực thu, số dư còn phải thu hiện tại, số đơn tạo trong kỳ và giờ sân theo ngày chơi.
- Xu hướng tiền thu có trục VND, bảng tiền theo kỳ có tìm kiếm/phân trang, cơ cấu phương thức thu, trạng thái đơn hiện tại và bảng theo sân.
- CSV UTF-8 có BOM dùng cùng bộ lọc/validation với trang, escape dấu phân cách/dấu nháy/xuống dòng và chống công thức từ nhãn; xuất không cần dịch vụ ngoài.
- Đổi bộ lọc chưa Áp dụng sẽ khóa nút CSV để tránh tải nhầm phạm vi. Tháng/ngày không phát sinh vẫn có dòng 0; không vẽ tỷ trọng giả khi không có tiền.
- Dropdown riêng hỗ trợ chuột, phím mũi tên, Home/End/Enter/Tab/Escape và gõ tìm tên; chỉ hiển thị sân thuộc môn, tự bỏ sân không hợp lệ khi đổi môn. Không dùng HTML từ nhãn người dùng để dựng option.

## Nguồn dữ liệu, công thức và mốc thời gian

Mọi ngày hiển thị theo **UTC+7**. Gọi `D1` là ngày đầu, `D2` là ngày cuối. Khoảng truy vấn là **[00:00 D1, 00:00 ngày sau D2)**; số ngày `N = D2.DayNumber - D1.DayNumber + 1`, `1 ≤ N ≤ 366`. Cột `datetimeoffset` được đổi về giờ Việt Nam trước khi gom ngày trong SQL.

| Chỉ số | Công thức / điều kiện |
| --- | --- |
| Tiền thực thu | `SUM(Payments.Amount)` với `Payments.PaidAt` trong kỳ và đơn thuộc môn/sân đã chọn. Cộng từng Payment đúng một lần; không cộng các `VnpayPaymentAttempts`. |
| Tiền hôm nay | Cùng công thức trên với D1 = D2 = ngày Việt Nam hiện tại. |
| Thu VNPay | Tổng Payment có `Method = vnpay` trong phạm vi. Đây là **một phần của tổng thực thu**, không cộng thêm lần nữa. |
| Thu khác | `Tổng thực thu - Thu VNPay`; bảng phương thức tách cash/transfer và nhãn khác. |
| Tỷ trọng phương thức | `Tiền phương thức / Tổng thực thu × 100%`; tổng bằng 0 thì không chia/vẽ tỷ trọng. |
| Đơn hủy có tiền | Tiền đã thu của các đơn có trạng thái hiện tại `cancelled`. Số đơn là DISTINCT BookingId trong cùng tập khoản thu, không nhân lên theo số khoản/ngày/phương thức. Khoản tiền vẫn nằm trong tổng thu và được cảnh báo để đối soát. |
| Đơn tạo trong kỳ | Đếm Bookings có `CreatedAt` trong kỳ, tách theo **trạng thái hiện tại** pending/confirmed/completed/cancelled. Không suy diễn số lần đổi trạng thái trong kỳ. |
| Số dư một đơn | `MAX(Bookings.TotalAmount - SUM(tất cả Payments của đơn), 0)`. |
| Còn phải thu trên Báo cáo | Cộng số dư của confirmed/completed **được tạo trong kỳ**. Trừ mọi khoản thu của các đơn đó, kể cả ngoài kỳ; đây là dư nợ hiện tại của nhóm đơn, không phải số dư tại cuối kỳ. Pending/cancelled không tính. |
| Đơn theo ngày chơi | Đếm confirmed/completed có `StartsAt` thuộc kỳ. |
| Giờ sân | `SUM(DATEDIFF(minute, StartsAt, EndsAt)) / 60m` của nhóm đơn theo ngày chơi ở trên. Không tính pending/cancelled và không thay giá đã chốt bằng giá sân hiện tại. |
| Thu trung bình mỗi ngày | `Tổng thực thu / N`, bao gồm ngày không phát sinh; chỉ làm tròn VND khi hiển thị. |
| Đơn đang giữ chỗ | pending có `CreatedAt > now - 20 phút`. Khách có 15 phút thanh toán, backend giữ 20 phút để chờ IPN; không thay đổi quy tắc này. |
| Giữ chỗ quá hạn cần kiểm tra | pending có `CreatedAt ≤ now - 20 phút` và chưa có Payment VNPay. Dashboard đọc không tự đổi trạng thái. Tác vụ hết hạn hiện có vẫn chạy bình thường. |
| Hết giờ còn thiếu tiền | confirmed, `EndsAt ≤ now`, tổng Payment nhỏ hơn TotalAmount. |
| Đủ tiền chưa hoàn thành | confirmed, `EndsAt ≤ now`, tổng Payment lớn hơn hoặc bằng TotalAmount. |
| Sân hoạt động | Đếm Courts có `Status = active` tại thời điểm đọc. |

Bộ lọc môn/sân áp dụng thống nhất cho tiền, đơn và giờ sân. Sân inactive vẫn được xem lịch sử. Nhãn tên/môn sân và trạng thái đơn là hiện tại. `Bookings.TotalAmount` giữ tổng giá đã chốt lúc đặt; cọc theo quy tắc sẵn có `Ceiling(TotalAmount × 0.30)` VND.

## Validation, quyền truy cập và giao diện

- Server kiểm tra ngày ISO có thật, ngày được truyền rỗng, ngày đảo, giới hạn 366 ngày tính cả hai đầu, tham số lặp, ID không dương/tràn số/không tồn tại, sân không thuộc môn và nhóm ngày/tháng không được hỗ trợ. Trang và CSV dùng chung kiểm tra.
- Tổng quan chỉ nhận 7 hoặc 14 ngày. Browser kiểm tra lại khi nhập; xóa ngày bắt đầu trả giới hạn ngày kết thúc về đúng trạng thái. Năm nhuận và biên UTC được kiểm thử.
- Cả Tổng quan/Báo cáo/CSV yêu cầu đăng nhập nhân viên; dữ liệu trả về `no-store`. Không thêm role mới hoặc bỏ xác thực.
- Thẻ số liệu, biểu đồ, menu và cảnh báo hỗ trợ sáng/tối, desktop/mobile. Giữ scrollbar ổn định, preload font và render trang đầu bảng từ server để hạn chế giật khi chuyển trang. Không thêm thư viện trả phí hay gọi nguồn biểu đồ bên ngoài.

## Phần thay đổi đi kèm trong branch

Branch giữ bản sửa chống giật và kết quả **gỡ chat realtime khách–nhân viên** theo yêu cầu trước. Không có route/UI/hub chat hoạt động; SignalR cập nhật lịch sân vẫn giữ nguyên.

Ba migration chat đã tồn tại cùng model/mapping và hai bảng lịch sử được giữ để tương thích database đã áp dụng migration. Không drop bảng hoặc dữ liệu. Vì vậy so với main cũ, diff vẫn có migration chat lịch sử dù tính năng đã bỏ. Có 10 bảng nghiệp vụ đang dùng và 2 bảng chat lịch sử. Không sinh migration mới cho phần analytics.

Công cụ `database/demo` chỉ cho phép local SportCourtManager ở 127.0.0.1,14333, thêm dữ liệu theo ngày trong transaction, kiểm tra lịch và tiền, chạy lại cùng ngày không thêm trùng. Chỉ có code công cụ trong Git; database/backup, thông tin cấu hình riêng, tài liệu PowerPoint/Word cá nhân và thư mục tmp không được push.

## Kiểm thử đã thực hiện

- Build Release: **0 lỗi, 0 cảnh báo**; EF xác nhận không có model change chờ migration.
- **51 analytics**: biên UTC+7, 366/367, năm nhuận, ngày/mã/tham số sai, khác kỳ tạo-thu-chơi, nhiều khoản/đơn, đơn hủy, dư nợ không âm, lọc, CSV và điều kiện cảnh báo; dữ liệu fixture rollback.
- **64 HTTP**: đăng nhập, no-store, validation trang/export, CSV UTF-8 và số liệu khớp truy vấn SQL độc lập, kỳ rỗng, tài nguyên dropdown.
- **27 đặt sân + 33 SQL hồi quy**: validation, tranh chấp đặt trùng, khóa giờ, giá đổi, IPN giả/hợp lệ/lặp, thu trùng/vượt, cửa sổ 15/20 phút, hết hạn và hoàn thành.
- **42 kiểm tra trình duyệt**: dropdown bằng chuột/bàn phím, tìm kiếm/phân trang, CSV/bộ lọc, breadcrumb/nút báo cáo/cảnh báo, sáng/tối, viewport 1440×1000 và 390×844, không tràn ngang/không lệch ngang nội dung; không có lỗi console quan sát được.
- Tổng **175 unit/SQL/HTTP + 42 trình duyệt = 217 kiểm tra đạt**. Đối chiếu SQL hiện tại: thu 03/12/2026 5.040.000 VND; tháng 11/2026 57.992.000 VND và 302 đơn; dữ liệu demo không có lịch hiệu lực trùng, chồng khóa giờ, completed chưa đủ tiền hoặc thu vượt.

Chi tiết: `docs/analytics-final-review-2026-12-03.md`, công thức và nghiên cứu: `docs/overview-reports-plan.md`.

## Giới hạn cần biết

- Số liệu đọc khi tải/làm mới, không phải realtime và không cam kết snapshot giao dịch nhất quán giữa mọi truy vấn khi người khác đang ghi dữ liệu.
- Chưa có nghiệp vụ hoàn tiền/chi phí hoặc lịch sử năng lực hoạt động sân, nên không hiển thị lợi nhuận, tiền đã hoàn hay tỷ lệ lấp đầy lịch sử.
- Không chạy giao dịch VNPay Sandbox bên ngoài trong lượt kiểm thử cuối. Các ca IPN kiểm thử cục bộ; dữ liệu VNPay demo là mô phỏng, không phải tiền do gateway xác nhận.
- Chưa load test, kiểm thử screen reader thực tế, Safari/Firefox hay thiết bị di động vật lý. Không tuyên bố toàn web không thể có bug.
