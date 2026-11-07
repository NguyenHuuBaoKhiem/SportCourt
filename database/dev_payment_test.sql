-- Development only. Run immediately before testing VNPay; pending bookings expire after 15 minutes.
-- This script adds one isolated test court, customer and booking. It never changes schema.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'SportCourtManager'
    THROW 50001, 'Connect to SportCourtManager before running this test script.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @sportId int = (SELECT TOP (1) Id FROM dbo.Sports WHERE Code = 'football');
    IF @sportId IS NULL
        THROW 50002, 'Football sport seed is missing.', 1;

    DECLARE @suffix varchar(12) = LEFT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 12);
    DECLARE @bookingCode varchar(20) = 'TEST-' + @suffix;
    DECLARE @phone varchar(20);
    WHILE @phone IS NULL OR EXISTS (SELECT 1 FROM dbo.Customers WHERE Phone = @phone)
        SET @phone = '090' + RIGHT('0000000' + CONVERT(varchar(7), ABS(CHECKSUM(NEWID()) % 10000000)), 7);

    INSERT dbo.Courts (SportId, Name, Location, HourlyRate, Status, CreatedAt)
    VALUES (@sportId, N'[TEST] VNPay ' + @suffix, N'Sân thử thanh toán', 200000, 'active', SYSUTCDATETIME());
    DECLARE @courtId int = CONVERT(int, SCOPE_IDENTITY());

    INSERT dbo.CourtOpeningHours (CourtId, DayOfWeek, OpensAt, ClosesAt)
    SELECT @courtId, dayNumber, '06:00:00', '22:00:00'
    FROM (VALUES (0), (1), (2), (3), (4), (5), (6)) AS days(dayNumber);

    INSERT dbo.Customers (FullName, Phone, CreatedAt)
    VALUES (N'Khách thử VNPay', @phone, SYSUTCDATETIME());
    DECLARE @customerId int = CONVERT(int, SCOPE_IDENTITY());

    DECLARE @localTomorrow date = DATEADD(day, 1, CONVERT(date, SWITCHOFFSET(SYSDATETIMEOFFSET(), '+07:00')));
    DECLARE @startsAt datetimeoffset(0) = TODATETIMEOFFSET(
        DATEADD(hour, 10, CONVERT(datetime2(0), @localTomorrow)), '+07:00');

    INSERT dbo.Bookings (BookingCode, CourtId, CustomerId, StartsAt, EndsAt,
        TotalAmount, Status, Notes, CreatedAt)
    VALUES (@bookingCode, @courtId, @customerId, @startsAt,
        DATEADD(hour, 1, @startsAt), 200000, 'pending', N'Đơn thử VNPay Sandbox', SYSUTCDATETIME());

    COMMIT TRANSACTION;

    SELECT @bookingCode AS BookingCode, @phone AS Phone,
        CAST(200000 AS decimal(12,2)) AS TotalAmount,
        CAST(60000 AS decimal(12,2)) AS DepositAmount,
        DATEADD(minute, 15, SYSUTCDATETIME()) AS ApproximateHoldEndsUtc;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
