# Dữ liệu demo cho Tổng quan và Báo cáo

Công cụ chỉ thêm dữ liệu giả lập vào **SportCourtManager tại 127.0.0.1,14333**. Không sửa/xóa dữ liệu có sẵn, không đổi schema và không gọi API thanh toán. VNPay `succeeded` trong bộ dữ liệu này là mô phỏng cục bộ, không phải giao dịch được nhà cung cấp xác nhận.

Bộ dữ liệu gồm 32 liên hệ giả lập có số điện thoại Việt Nam 10 chữ số; đơn trên các sân active hiện có từ 29 ngày trước tới 7 ngày sau ngày chạy; cọc 30%, thu đủ/thu thiếu, tiền mặt/chuyển khoản, hủy trước/sau cọc và giữ chỗ còn hạn. Số lượng đơn tùy sân và lịch trống. Đơn giữ chỗ vẫn hết hạn theo quy tắc bình thường 15/20 phút; không giữ trạng thái pending giả vĩnh viễn. Không dùng các số điện thoại giả lập để liên lạc.

Chạy tại thư mục gốc repo, Docker và SQL Server đã bật:

```powershell
$config = Get-Content .\src\SportCourt.Web\appsettings.Local.json -Raw | ConvertFrom-Json
$env:SPORTCOURT_TEST_CONNECTION = $config.ConnectionStrings.SportCourt
try {
    dotnet run --project database/demo/SportCourt.Demo.csproj -c Release -- --apply
} finally {
    Remove-Item Env:\SPORTCOURT_TEST_CONNECTION
}
```

Nếu web đang chạy và project đã build Release, thêm `-p:BuildProjectReferences=false` trước `-- --apply` để không build lại web đang mở. Bỏ `--apply` thì không ghi dữ liệu.

Mỗi ngày có marker riêng trong Notes và mã đơn dạng `SCyyMMddNNNN`; chạy lại cùng ngày không thêm trùng. Công cụ tạo toàn bộ dữ liệu trong một transaction, kiểm tra trước commit và tránh các lịch đặt/khóa giờ có sẵn. Chỉ chạy thủ công khi cần dữ liệu demo; không đăng ký tự chạy khi khởi động web. Không có thao tác dọn dữ liệu tự động.
