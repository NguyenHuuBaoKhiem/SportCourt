-- Optional development/demo data. Run only against SportCourtManager.
-- Existing [TEST] courts are hidden, not deleted: their bookings and payments remain intact.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'SportCourtManager'
    THROW 51000, 'This script must run in SportCourtManager.', 1;

BEGIN TRANSACTION;

UPDATE dbo.Courts
SET Status = 'inactive'
WHERE LEFT(Name, 6) = N'[TEST]' AND Status = 'active';
DECLARE @HiddenTestCourts int = @@ROWCOUNT;

-- Repair only the known mojibake in earlier VNPay test fixtures.
UPDATE dbo.Courts
SET Location = N'Sân thử thanh toán'
WHERE LEFT(Name, 12) = N'[TEST] VNPay'
  AND Location = N'SĂ¢n thá»­ thanh toĂ¡n';

UPDATE dbo.Customers
SET FullName = N'Khách thử VNPay'
WHERE FullName = N'KhĂ¡ch thá»­ VNPay'
  AND EXISTS (
      SELECT 1 FROM dbo.Bookings b
      JOIN dbo.Courts c ON c.Id = b.CourtId
      WHERE b.CustomerId = dbo.Customers.Id AND LEFT(c.Name, 12) = N'[TEST] VNPay'
  );

DECLARE @Seed TABLE (
    SportCode varchar(30) PRIMARY KEY,
    Name nvarchar(120) NOT NULL,
    Location nvarchar(255) NOT NULL,
    Description nvarchar(500) NOT NULL,
    HourlyRate decimal(12, 2) NOT NULL,
    ImageUrl nvarchar(1000) NOT NULL,
    AltText nvarchar(200) NOT NULL
);

INSERT INTO @Seed (SportCode, Name, Location, Description, HourlyRate, ImageUrl, AltText)
VALUES
    ('football', N'Sân mẫu Bóng đá', N'Khu thể thao SportCourt · Khu A', N'Sân mẫu để trải nghiệm quy trình tìm và đặt sân bóng đá.', 300000, N'/landing-courts/football.svg', N'Minh họa sân bóng đá'),
    ('volleyball', N'Sân mẫu Bóng chuyền', N'Khu thể thao SportCourt · Khu B', N'Sân mẫu để trải nghiệm quy trình tìm và đặt sân bóng chuyền.', 180000, N'/landing-courts/volleyball.svg', N'Minh họa sân bóng chuyền'),
    ('basketball', N'Sân mẫu Bóng rổ', N'Khu thể thao SportCourt · Khu C', N'Sân mẫu để trải nghiệm quy trình tìm và đặt sân bóng rổ.', 200000, N'/landing-courts/basketball.svg', N'Minh họa sân bóng rổ'),
    ('pickleball', N'Sân mẫu Pickleball', N'Khu thể thao SportCourt · Khu D', N'Sân mẫu để trải nghiệm quy trình tìm và đặt sân pickleball.', 120000, N'/landing-courts/pickleball.svg', N'Minh họa sân pickleball'),
    ('badminton', N'Sân mẫu Cầu lông', N'Khu thể thao SportCourt · Khu E', N'Sân mẫu để trải nghiệm quy trình tìm và đặt sân cầu lông.', 100000, N'/landing-courts/badminton.svg', N'Minh họa sân cầu lông');

IF (SELECT COUNT(*) FROM dbo.Sports s JOIN @Seed d ON d.SportCode = s.Code) <> 5
    THROW 51001, 'The five seeded sports are required before demo courts.', 1;

INSERT INTO dbo.Courts (SportId, Name, Location, Description, ImageUrl, HourlyRate, Status, CreatedAt)
SELECT s.Id, d.Name, d.Location, d.Description, d.ImageUrl, d.HourlyRate, 'active',
       TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')
FROM @Seed d
JOIN dbo.Sports s ON s.Code = d.SportCode
WHERE NOT EXISTS (SELECT 1 FROM dbo.Courts c WHERE c.Name = d.Name);
DECLARE @AddedDemoCourts int = @@ROWCOUNT;

INSERT INTO dbo.CourtOpeningHours (CourtId, DayOfWeek, OpensAt, ClosesAt)
SELECT c.Id, v.DayOfWeek, CAST('06:00:00' AS time), CAST('22:00:00' AS time)
FROM @Seed d
JOIN dbo.Courts c ON c.Name = d.Name
CROSS JOIN (VALUES (0), (1), (2), (3), (4), (5), (6)) v(DayOfWeek)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.CourtOpeningHours h WHERE h.CourtId = c.Id AND h.DayOfWeek = v.DayOfWeek
);

INSERT INTO dbo.CourtImages (CourtId, ImageUrl, AltText, SortOrder)
SELECT c.Id, d.ImageUrl, d.AltText, 0
FROM @Seed d
JOIN dbo.Courts c ON c.Name = d.Name
WHERE NOT EXISTS (SELECT 1 FROM dbo.CourtImages i WHERE i.CourtId = c.Id);

COMMIT TRANSACTION;
SELECT @HiddenTestCourts AS HiddenTestCourts, @AddedDemoCourts AS AddedDemoCourts;
