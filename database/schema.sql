USE master;
GO
IF DB_ID(N'SportCourtManager') IS NULL CREATE DATABASE SportCourtManager;
GO
USE SportCourtManager;
GO
SET XACT_ABORT ON;
GO
CREATE TABLE dbo.Sports (
 Id int IDENTITY(1,1) PRIMARY KEY,
 Code varchar(30) NOT NULL UNIQUE,
 Name nvarchar(80) NOT NULL UNIQUE
);
CREATE TABLE dbo.Courts (
 Id int IDENTITY(1,1) PRIMARY KEY,
 SportId int NOT NULL REFERENCES dbo.Sports(Id),
 Name nvarchar(120) NOT NULL,
 Location nvarchar(255) NOT NULL,
 Description nvarchar(max) NULL,
 ImageUrl nvarchar(1000) NULL,
 HourlyRate decimal(12,2) NOT NULL CHECK (HourlyRate >= 0),
 Status varchar(20) NOT NULL DEFAULT 'active' CHECK (Status IN ('active','inactive')),
 CreatedAt datetimeoffset(0) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
CREATE TABLE dbo.Customers (
 Id int IDENTITY(1,1) PRIMARY KEY,
 FullName nvarchar(120) NOT NULL,
 Phone varchar(20) NOT NULL UNIQUE,
 Email nvarchar(255) NULL,
 Notes nvarchar(max) NULL,
 CreatedAt datetimeoffset(0) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
CREATE TABLE dbo.StaffUsers (
 Id int IDENTITY(1,1) PRIMARY KEY,
 UserName nvarchar(100) NOT NULL UNIQUE,
 PasswordHash nvarchar(500) NOT NULL,
 DisplayName nvarchar(120) NOT NULL,
 IsActive bit NOT NULL DEFAULT 1,
 CreatedAt datetimeoffset(0) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
CREATE TABLE dbo.Bookings (
 Id int IDENTITY(1,1) PRIMARY KEY,
 BookingCode varchar(20) NOT NULL UNIQUE,
 CourtId int NOT NULL REFERENCES dbo.Courts(Id),
 CustomerId int NOT NULL REFERENCES dbo.Customers(Id),
 StartsAt datetimeoffset(0) NOT NULL,
 EndsAt datetimeoffset(0) NOT NULL,
 TotalAmount decimal(12,2) NOT NULL CHECK (TotalAmount >= 0),
 Status varchar(20) NOT NULL DEFAULT 'pending' CHECK (Status IN ('pending','confirmed','completed','cancelled')),
 Notes nvarchar(max) NULL,
 CreatedAt datetimeoffset(0) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
 CONSTRAINT CK_Bookings_Time CHECK (EndsAt > StartsAt)
);
CREATE TABLE dbo.Payments (
 Id int IDENTITY(1,1) PRIMARY KEY,
 BookingId int NOT NULL REFERENCES dbo.Bookings(Id),
 Amount decimal(12,2) NOT NULL CHECK (Amount > 0),
 Method varchar(20) NOT NULL CHECK (Method IN ('cash','transfer')),
 PaidAt datetimeoffset(0) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
 Note nvarchar(500) NULL
);
CREATE TABLE dbo.CourtBlocks (
 Id int IDENTITY(1,1) PRIMARY KEY,
 CourtId int NOT NULL REFERENCES dbo.Courts(Id),
 StartsAt datetimeoffset(0) NOT NULL,
 EndsAt datetimeoffset(0) NOT NULL,
 Reason nvarchar(255) NULL,
 CONSTRAINT CK_CourtBlocks_Time CHECK (EndsAt > StartsAt)
);
CREATE INDEX IX_Courts_Sport_Status ON dbo.Courts(SportId,Status);
CREATE INDEX IX_Bookings_Court_Time ON dbo.Bookings(CourtId,StartsAt,EndsAt) INCLUDE (Status);
CREATE INDEX IX_Bookings_Customer_Time ON dbo.Bookings(CustomerId,StartsAt DESC);
CREATE INDEX IX_Payments_Booking ON dbo.Payments(BookingId);
CREATE INDEX IX_Payments_PaidAt ON dbo.Payments(PaidAt);
CREATE INDEX IX_CourtBlocks_Court_Time ON dbo.CourtBlocks(CourtId,StartsAt,EndsAt);
GO
INSERT INTO dbo.Sports(Code,Name) VALUES
 ('football',N'Bóng đá'),('volleyball',N'Bóng chuyền'),
 ('basketball',N'Bóng rổ'),('pickleball',N'Pickleball'),
 ('badminton',N'Cầu lông');
GO

IF OBJECT_ID(N'dbo.CourtOpeningHours', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CourtOpeningHours (
        Id int IDENTITY(1,1) PRIMARY KEY,
        CourtId int NOT NULL REFERENCES dbo.Courts(Id),
        DayOfWeek tinyint NOT NULL CHECK (DayOfWeek BETWEEN 0 AND 6),
        OpensAt time(0) NOT NULL,
        ClosesAt time(0) NOT NULL,
        CONSTRAINT CK_CourtOpeningHours_Time CHECK (ClosesAt > OpensAt),
        CONSTRAINT UQ_CourtOpeningHours_Court_Day UNIQUE (CourtId, DayOfWeek)
    );
END;
GO
IF OBJECT_ID(N'dbo.CourtImages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CourtImages (
        Id int IDENTITY(1,1) PRIMARY KEY,
        CourtId int NOT NULL REFERENCES dbo.Courts(Id),
        ImageUrl nvarchar(1000) NOT NULL,
        AltText nvarchar(200) NULL,
        SortOrder int NOT NULL DEFAULT 0 CHECK (SortOrder >= 0)
    );
    CREATE INDEX IX_CourtImages_Court_Sort ON dbo.CourtImages(CourtId, SortOrder, Id);
END;
GO

