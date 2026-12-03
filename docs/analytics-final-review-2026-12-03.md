# Kiểm thử cuối Tổng quan và Báo cáo

Ngày kiểm tra: **03/12/2026**, giờ Việt Nam (UTC+7). Code được kiểm tra: **47eb8e7**, branch `codex/overview-reports`. SQL Server local `SportCourtManager`; web `http://localhost:5284`.

## Kết quả

Không phát hiện lỗi chức năng trong các trường hợp đã thực hiện. **175 kiểm tra unit/SQL/HTTP và 42 kiểm tra trình duyệt đều đạt**. Không cần sửa thêm code chức năng trong lượt này.

| Nhóm kiểm tra | Số đạt | Nội dung chính |
| --- | ---: | --- |
| Analytics | 51 | Biên ngày UTC+7, 366/367 ngày, năm nhuận, ngày sai/trống, tham số trùng, ID sai, tiền/đơn/giờ chơi khác kỳ, nhiều khoản thu trên một đơn, dư nợ không âm, đơn hủy có tiền, lọc sân/môn, CSV và điều kiện cảnh báo |
| HTTP | 64 | Yêu cầu đăng nhập cả trang/CSV, no-store, lỗi bộ lọc, kỳ hợp lệ và kỳ trống, CSV UTF-8/BOM, tên file, nội dung khớp SQL cùng phạm vi, tài nguyên dropdown mới tải được |
| Đặt sân | 27 | Validation tên/số điện thoại/ngày/giờ/giá, cọc 30%, cửa sổ 15/20 phút, tra cứu đơn |
| SQL hồi quy | 33 | Đặt đồng thời không trùng, khóa giờ, giá thay đổi, IPN giả/hợp lệ/lặp, thu tiền/thu trùng/thu vượt, điều kiện hoàn thành và hết hạn giữ chỗ |
| Trình duyệt | 42 | Bốn dropdown, chuột và phím mũi tên/Home/End/Enter/Tab/Escape, gõ tên môn, đổi môn bỏ sân sai, ngày trống/ngược/366/367, khóa/mở CSV, query đúng khi áp dụng, tìm kiếm/phân trang, breadcrumb, nút báo cáo, nhóm cảnh báo, sáng/tối và responsive |

Build Release: **0 lỗi, 0 cảnh báo**. EF xác nhận **không có thay đổi model chờ migration**. Log web không ghi nhận `fail:` hoặc exception chưa xử lý trong lượt chạy cuối. HTTP local có cảnh báo không xác định cổng HTTPS; đây là profile kiểm thử HTTP, không phải lỗi tính số liệu.

## Đối chiếu dữ liệu đang hiển thị

Truy vấn trực tiếp bảng nghiệp vụ, độc lập với phần hiển thị:

- Sân active: **5**, khớp Tổng quan.
- Thu ngày 03/12/2026: **5.040.000 VND**, khớp Tổng quan.
- Thu tháng 11/2026: **57.992.000 VND**, **302 đơn tạo trong tháng**, khớp bộ đọc Báo cáo.
- Kỳ 27/11–03/12/2026 hiển thị **15.642.000 VND**, **93 đơn tạo**, **94 giờ sân**.
- CSV lọc Cầu lông tháng 11 đối chiếu với truy vấn SQL cùng bộ lọc, không dùng số kỳ vọng viết cứng từ bộ dữ liệu cũ.
- Dữ liệu demo: **0** lịch hiệu lực trùng nhau, **0** lịch chồng khóa giờ, **0** đơn hoàn thành thiếu tiền/chưa hết giờ, **0** đơn thu vượt tổng, **0** ngày tạo đơn ở tương lai. **317/317** khoản VNPay giả lập có liên kết lần thử thanh toán tương ứng.

Các đơn demo pending vẫn tự hết hạn sau 20 phút theo thiết kế, vì vậy nhóm giữ chỗ có thể về 0 sau lúc tạo dữ liệu; không duy trì trạng thái chờ giả để làm đẹp dashboard.

## Giao diện và thao tác

Đã kiểm tra trên trình duyệt tích hợp ở viewport **1440×1000** và **390×844**. Trang không tràn ngang trên màn hình nhỏ; menu nằm trong viewport. Tổng quan và Báo cáo giữ cùng tọa độ/chiều rộng nội dung khi đổi trang. Nhãn Quản trị không điều hướng. Nút báo cáo giữ đúng khoảng ngày. Nhóm cần kiểm tra mở đúng điều kiện lọc. Không có lỗi console quan sát được.

Đổi bộ lọc chưa áp dụng sẽ khóa CSV. Sau khi áp dụng, CSV mở lại và mang cùng ngày/môn/sân/kỳ tổng hợp. Chuyển trang trong bảng không đổi tổng của kỳ; tìm kiếm tìm được cả dữ liệu trên trang khác.

## Phạm vi và giới hạn

- Kết quả áp dụng cho hai trang và phần hồi quy cục bộ liên quan; không phải cam kết toàn hệ thống không thể phát sinh lỗi.
- Lượt này **không thực hiện một giao dịch VNPay Sandbox qua cổng bên ngoài**. Ca IPN là kiểm thử tích hợp cục bộ có chữ ký và database; các khoản VNPay demo là mô phỏng đã đánh dấu.
- Chưa kiểm thử tải nhiều người dùng, trình đọc màn hình thực tế, Safari/Firefox hoặc điện thoại vật lý. Responsive được kiểm tra qua viewport trình duyệt.
- Số liệu cập nhật khi tải/làm mới. Các phần của báo cáo vẫn dùng nhiều truy vấn đọc; nếu người khác ghi dữ liệu đồng thời, có thể cần làm mới để đối chiếu toàn bộ. Trạng thái và dư nợ là hiện tại, không phải snapshot cuối kỳ kế toán.
- Project chưa có chi phí/hoàn tiền, nên không báo lợi nhuận hoặc số tiền đã hoàn.

## Dọn kiểm thử và trạng thái bàn giao

Dữ liệu analytics kiểm thử nằm trong transaction đã rollback; fixture hồi quy và tài khoản kiểm thử tạm đã được dọn. Không xóa bộ dữ liệu demo hay dữ liệu người dùng. Tiến trình web cũ không còn chạy khi bắt đầu kiểm tra HTTP; đã khởi động lại và kiểm tra thành công tại cổng **5284**. Không push hoặc merge trong lượt này.

Log chi tiết cục bộ nằm ở `tmp/final-analytics-review/` (không đưa vào Git). Báo cáo này là bản tổng hợp được lưu trong repo.
