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

