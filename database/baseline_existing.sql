-- Run only on an existing SportCourtManager database created with schema.sql.
-- Marks the existing 9-table schema as InitialCreate without recreating tables.
USE SportCourtManager;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.Sports', N'U') IS NULL
 OR OBJECT_ID(N'dbo.Courts', N'U') IS NULL
 OR OBJECT_ID(N'dbo.Customers', N'U') IS NULL
 OR OBJECT_ID(N'dbo.StaffUsers', N'U') IS NULL
 OR OBJECT_ID(N'dbo.Bookings', N'U') IS NULL
 OR OBJECT_ID(N'dbo.Payments', N'U') IS NULL
 OR OBJECT_ID(N'dbo.CourtBlocks', N'U') IS NULL
 OR OBJECT_ID(N'dbo.CourtOpeningHours', N'U') IS NULL
 OR OBJECT_ID(N'dbo.CourtImages', N'U') IS NULL
    THROW 51000, 'SportCourt schema is incomplete; do not baseline.', 1;

IF (SELECT COUNT(*) FROM dbo.Sports
    WHERE (Id = 1 AND Code = 'football')
       OR (Id = 2 AND Code = 'volleyball')
       OR (Id = 3 AND Code = 'basketball')
       OR (Id = 4 AND Code = 'pickleball')
       OR (Id = 5 AND Code = 'badminton')) <> 5
    THROW 51001, 'Sport seed data does not match InitialCreate.', 1;

IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    CREATE TABLE dbo.__EFMigrationsHistory (
        MigrationId nvarchar(150) NOT NULL PRIMARY KEY,
        ProductVersion nvarchar(32) NOT NULL
    );

IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'20261103064310_InitialCreate')
    INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261103064310_InitialCreate', N'10.0.14');

COMMIT TRANSACTION;
GO
