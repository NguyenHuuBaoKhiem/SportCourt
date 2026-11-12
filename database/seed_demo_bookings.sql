-- Optional, repeatable BTL presentation data for SportCourtManager only.
-- VNPay rows below are simulated local records; no Sandbox payment is made.
-- Run after seed_demo_courts.sql. Existing BTL booking codes are not reinserted.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

IF DB_NAME() <> N'SportCourtManager'
    THROW 51000, 'This script must run in SportCourtManager.', 1;

DECLARE @Now datetimeoffset(0) = TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');
DECLARE @Today date = CONVERT(date, SWITCHOFFSET(@Now, '+07:00'));

DECLARE @Courts TABLE (SportCode varchar(30) PRIMARY KEY, CourtId int NOT NULL, HourlyRate decimal(12,2) NOT NULL);
INSERT INTO @Courts (SportCode, CourtId, HourlyRate)
SELECT s.Code, c.Id, c.HourlyRate
FROM dbo.Courts c JOIN dbo.Sports s ON s.Id = c.SportId
WHERE c.Status = 'active' AND (
    (s.Code = 'football' AND c.Name = N'Sân mẫu Bóng đá') OR
    (s.Code = 'volleyball' AND c.Name = N'Sân mẫu Bóng chuyền') OR
    (s.Code = 'basketball' AND c.Name = N'Sân mẫu Bóng rổ') OR
    (s.Code = 'pickleball' AND c.Name = N'Sân mẫu Pickleball') OR
    (s.Code = 'badminton' AND c.Name = N'Sân mẫu Cầu lông'));

IF (SELECT COUNT(*) FROM @Courts) <> 5 OR EXISTS (SELECT 1 FROM @Courts WHERE HourlyRate <= 0)
    THROW 51001, 'Five active demo courts with positive rates are required.', 1;

DECLARE @Seed TABLE (
    SeedNo tinyint PRIMARY KEY,
    SportCode varchar(30) NOT NULL,
    FullName nvarchar(120) NOT NULL,
    Phone varchar(20) NOT NULL UNIQUE,
    DayOffset smallint NOT NULL,
    StartHour tinyint NOT NULL,
    Hours tinyint NOT NULL,
    Status varchar(20) NOT NULL,
    Scenario varchar(20) NOT NULL
);
INSERT INTO @Seed (SeedNo, SportCode, FullName, Phone, DayOffset, StartHour, Hours, Status, Scenario)
VALUES
    (1, 'football',   N'Nguyễn Minh Anh',  '0327456810', -5, 18, 2, 'completed', 'full'),
    (2, 'volleyball', N'Trần Quốc Bảo',    '0371682945', -4, 19, 1, 'completed', 'full'),
    (3, 'basketball', N'Lê Hoàng Phúc',    '0835261749', -3, 17, 2, 'completed', 'full'),
    (4, 'pickleball', N'Phạm Ngọc Hà',     '0913826574', -2, 20, 1, 'completed', 'full'),
    (5, 'badminton',  N'Võ Gia Huy',       '0769142835', -1, 18, 2, 'completed', 'full'),
    (6, 'football',   N'Đặng Thu Trang',   '0356721489',  1, 18, 2, 'confirmed', 'deposit'),
    (7, 'volleyball', N'Bùi Nhật Nam',     '0884356721',  2, 17, 2, 'confirmed', 'deposit'),
    (8, 'basketball', N'Hồ Thanh Mai',     '0945618273',  3, 19, 2, 'confirmed', 'deposit'),
    (9, 'pickleball', N'Phan Đức Long',    '0782364195',  1,  8, 2, 'confirmed', 'full'),
    (10,'badminton',  N'Nguyễn Thảo Vy',   '0569182734',  2, 20, 1, 'confirmed', 'deposit'),
    (11,'football',   N'Trịnh Quang Huy',  '0387452169',  2,  9, 1, 'cancelled', 'none'),
    (12,'basketball', N'Lâm Khánh Linh',   '0861234759',  1,  7, 2, 'cancelled', 'none'),
    (13,'volleyball', N'Đỗ Tuấn Kiệt',    '0978523641', -1,  8, 1, 'cancelled', 'none'),
    (14,'pickleball', N'Mai Ngọc Lan',     '0334961782',  3, 15, 2, 'pending',   'none'),
    (15,'badminton',  N'Huỳnh Gia Bảo',    '0852736419', -2,  7, 1, 'cancelled', 'late'),
    (16,'football',   N'Vũ Hồng Nhung',    '0926147358',  3, 20, 2, 'confirmed', 'deposit');

IF EXISTS (SELECT 1 FROM @Seed WHERE StartHour < 6 OR StartHour + Hours > 22 OR Hours < 1)
    THROW 51002, 'Seed contains a time outside 06:00-22:00.', 1;
IF EXISTS (SELECT 1 FROM @Seed s JOIN dbo.Customers c ON c.Phone = s.Phone WHERE c.FullName <> s.FullName)
    THROW 51003, 'A demo phone already belongs to another customer.', 1;

BEGIN TRANSACTION;

INSERT INTO dbo.Customers (FullName, Phone, CreatedAt)
SELECT s.FullName, s.Phone,
       CASE WHEN s.DayOffset < 0 THEN DATEADD(day, s.DayOffset - 2, @Now) ELSE DATEADD(day, -1, @Now) END
FROM @Seed s
WHERE NOT EXISTS (SELECT 1 FROM dbo.Customers c WHERE c.Phone = s.Phone);
DECLARE @AddedCustomers int = @@ROWCOUNT;

-- Refuse to overlap any active booking or maintenance block for a new demo row.
IF EXISTS (
    SELECT 1 FROM @Seed s JOIN @Courts c ON c.SportCode = s.SportCode
    CROSS APPLY (SELECT SWITCHOFFSET(TODATETIMEOFFSET(DATEADD(hour, s.StartHour,
        CONVERT(datetime2(0), DATEADD(day, s.DayOffset, @Today))), '+07:00'), '+00:00') AS StartsAt) t
    WHERE s.Status <> 'cancelled'
      AND NOT EXISTS (SELECT 1 FROM dbo.Bookings own WHERE own.BookingCode = CONCAT('BTL-', RIGHT(CONCAT('000', s.SeedNo), 3)))
      AND (EXISTS (SELECT 1 FROM dbo.Bookings b WHERE b.CourtId = c.CourtId AND b.Status <> 'cancelled'
            AND b.StartsAt < DATEADD(hour, s.Hours, t.StartsAt) AND b.EndsAt > t.StartsAt)
        OR EXISTS (SELECT 1 FROM dbo.CourtBlocks x WHERE x.CourtId = c.CourtId
            AND x.StartsAt < DATEADD(hour, s.Hours, t.StartsAt) AND x.EndsAt > t.StartsAt))
)
    THROW 51004, 'A demo slot overlaps an existing booking or block.', 1;

INSERT INTO dbo.Bookings (BookingCode, CourtId, CustomerId, StartsAt, EndsAt, TotalAmount, Status, Notes, CreatedAt)
SELECT CONCAT('BTL-', RIGHT(CONCAT('000', s.SeedNo), 3)), co.CourtId, customer.Id,
       t.StartsAt, DATEADD(hour, s.Hours, t.StartsAt), co.HourlyRate * s.Hours, s.Status,
       CASE WHEN s.Scenario = 'late' THEN N'Dữ liệu mẫu BTL: khoản cọc đến sau khi đơn đã hủy.'
            ELSE N'Dữ liệu mẫu phục vụ bài tập lớn.' END,
       CASE WHEN s.Status = 'pending' THEN @Now
            WHEN s.DayOffset < 0 THEN DATEADD(day, s.DayOffset - 2, @Now)
            ELSE DATEADD(day, -1, @Now) END
FROM @Seed s JOIN @Courts co ON co.SportCode = s.SportCode
JOIN dbo.Customers customer ON customer.Phone = s.Phone
CROSS APPLY (SELECT SWITCHOFFSET(TODATETIMEOFFSET(DATEADD(hour, s.StartHour,
    CONVERT(datetime2(0), DATEADD(day, s.DayOffset, @Today))), '+07:00'), '+00:00') AS StartsAt) t
WHERE NOT EXISTS (SELECT 1 FROM dbo.Bookings b WHERE b.BookingCode = CONCAT('BTL-', RIGHT(CONCAT('000', s.SeedNo), 3)));
DECLARE @AddedBookings int = @@ROWCOUNT;

-- The simulated successful VNPay attempt supplies the 30% deposit.
INSERT INTO dbo.Payments (BookingId, Amount, Method, PaidAt, Note)
SELECT b.Id, CEILING(b.TotalAmount * 0.30), 'vnpay',
       DATEADD(minute, CASE WHEN s.Scenario = 'late' THEN 18 ELSE 3 END, b.CreatedAt),
       N'Dữ liệu mẫu BTL; không phải giao dịch VNPay Sandbox thật.'
FROM @Seed s JOIN dbo.Bookings b ON b.BookingCode = CONCAT('BTL-', RIGHT(CONCAT('000', s.SeedNo), 3))
WHERE s.Scenario IN ('deposit', 'full', 'late')
  AND NOT EXISTS (SELECT 1 FROM dbo.Payments p WHERE p.BookingId = b.Id AND p.Method = 'vnpay');
DECLARE @AddedDeposits int = @@ROWCOUNT;

INSERT INTO dbo.VnpayPaymentAttempts
    (BookingId, PaymentId, TxnRef, Amount, Status, GatewayTransactionNo, ResponseCode, CreatedAt, ExpiresAt, CompletedAt)
SELECT b.Id, p.Id, CONCAT('BTL-VN-', RIGHT(CONCAT('000', s.SeedNo), 3)), p.Amount,
       'succeeded', NULL, '00', DATEADD(minute, 1, b.CreatedAt),
       DATEADD(minute, 15, b.CreatedAt), p.PaidAt
FROM @Seed s JOIN dbo.Bookings b ON b.BookingCode = CONCAT('BTL-', RIGHT(CONCAT('000', s.SeedNo), 3))
JOIN dbo.Payments p ON p.BookingId = b.Id AND p.Method = 'vnpay'
WHERE s.Scenario IN ('deposit', 'full', 'late')
  AND NOT EXISTS (SELECT 1 FROM dbo.VnpayPaymentAttempts a WHERE a.TxnRef = CONCAT('BTL-VN-', RIGHT(CONCAT('000', s.SeedNo), 3)));
DECLARE @AddedAttempts int = @@ROWCOUNT;

INSERT INTO dbo.Payments (BookingId, Amount, Method, PaidAt, Note)
SELECT b.Id, b.TotalAmount - CEILING(b.TotalAmount * 0.30),
       CASE WHEN s.SeedNo % 2 = 0 THEN 'cash' ELSE 'transfer' END,
       CASE WHEN b.Status = 'completed' THEN DATEADD(minute, 15, b.EndsAt)
            ELSE DATEADD(minute, 20, b.CreatedAt) END,
       N'Dữ liệu mẫu BTL: đã thu phần còn lại.'
FROM @Seed s JOIN dbo.Bookings b ON b.BookingCode = CONCAT('BTL-', RIGHT(CONCAT('000', s.SeedNo), 3))
WHERE s.Scenario = 'full'
  AND NOT EXISTS (SELECT 1 FROM dbo.Payments p WHERE p.BookingId = b.Id AND p.Method IN ('cash', 'transfer'));
DECLARE @AddedRemaining int = @@ROWCOUNT;

-- Maintenance blocks make the staff schedule page useful without occupying booked slots.
DECLARE @BlockSeed TABLE (
    SportCode varchar(30) PRIMARY KEY,
    DayOffset smallint NOT NULL,
    StartHour tinyint NOT NULL,
    EndHour tinyint NOT NULL,
    Reason nvarchar(255) NOT NULL UNIQUE
);
INSERT INTO @BlockSeed (SportCode, DayOffset, StartHour, EndHour, Reason)
VALUES
    ('football',    1,  6,  8, N'Bảo trì mặt sân (dữ liệu mẫu BTL)'),
    ('volleyball',  2, 10, 12, N'Kiểm tra hệ thống chiếu sáng (dữ liệu mẫu BTL)'),
    ('basketball',  3,  9, 10, N'Vệ sinh khu vực thi đấu (dữ liệu mẫu BTL)'),
    ('pickleball',  1, 12, 14, N'Sửa lưới sân (dữ liệu mẫu BTL)'),
    ('badminton',  -1,  9, 11, N'Bảo dưỡng sàn (dữ liệu mẫu BTL)');

IF EXISTS (SELECT 1 FROM @BlockSeed WHERE StartHour < 6 OR EndHour > 22 OR EndHour <= StartHour)
    THROW 51005, 'Block seed contains a time outside 06:00-22:00.', 1;
IF EXISTS (
    SELECT 1 FROM @BlockSeed s JOIN @Courts c ON c.SportCode = s.SportCode
    CROSS APPLY (SELECT SWITCHOFFSET(TODATETIMEOFFSET(DATEADD(hour, s.StartHour,
        CONVERT(datetime2(0), DATEADD(day, s.DayOffset, @Today))), '+07:00'), '+00:00') AS StartsAt) t
    WHERE NOT EXISTS (SELECT 1 FROM dbo.CourtBlocks own WHERE own.Reason = s.Reason)
      AND (EXISTS (SELECT 1 FROM dbo.Bookings b WHERE b.CourtId = c.CourtId AND b.Status <> 'cancelled'
            AND b.StartsAt < DATEADD(hour, s.EndHour - s.StartHour, t.StartsAt) AND b.EndsAt > t.StartsAt)
        OR EXISTS (SELECT 1 FROM dbo.CourtBlocks x WHERE x.CourtId = c.CourtId
            AND x.StartsAt < DATEADD(hour, s.EndHour - s.StartHour, t.StartsAt) AND x.EndsAt > t.StartsAt))
)
    THROW 51006, 'A demo maintenance block overlaps a booking or another block.', 1;

INSERT INTO dbo.CourtBlocks (CourtId, StartsAt, EndsAt, Reason)
SELECT c.CourtId, t.StartsAt, DATEADD(hour, s.EndHour - s.StartHour, t.StartsAt), s.Reason
FROM @BlockSeed s JOIN @Courts c ON c.SportCode = s.SportCode
CROSS APPLY (SELECT SWITCHOFFSET(TODATETIMEOFFSET(DATEADD(hour, s.StartHour,
    CONVERT(datetime2(0), DATEADD(day, s.DayOffset, @Today))), '+07:00'), '+00:00') AS StartsAt) t
WHERE NOT EXISTS (SELECT 1 FROM dbo.CourtBlocks own WHERE own.Reason = s.Reason);
DECLARE @AddedBlocks int = @@ROWCOUNT;

COMMIT TRANSACTION;

SELECT @AddedCustomers AS CustomersAdded, @AddedBookings AS BookingsAdded,
       @AddedDeposits AS DemoDepositsAdded, @AddedAttempts AS DemoAttemptsAdded,
       @AddedRemaining AS RemainingPaymentsAdded, @AddedBlocks AS BlocksAdded;
SELECT b.Status, COUNT(*) AS DemoBookings
FROM dbo.Bookings b WHERE b.BookingCode LIKE 'BTL-%'
GROUP BY b.Status ORDER BY b.Status;
