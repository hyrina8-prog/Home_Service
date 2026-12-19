/*
    Run this script once in SSMS against the same HomeServiceDB database
    used by the Admin/Manager dashboard.
    This table stores messages submitted through the Customer website.
*/
USE HomeServiceDB;
GO

IF OBJECT_ID('dbo.ContactMessage', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContactMessage
    (
        ContactMessageID INT IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_ContactMessage PRIMARY KEY,
        Name NVARCHAR(150) NOT NULL,
        Email NVARCHAR(255) NOT NULL,
        Subject NVARCHAR(200) NOT NULL,
        Message NVARCHAR(2000) NOT NULL,
        CreatedAt DATETIME2 NOT NULL
            CONSTRAINT DF_ContactMessage_CreatedAt DEFAULT (SYSDATETIME()),
        Status NVARCHAR(30) NOT NULL
            CONSTRAINT DF_ContactMessage_Status DEFAULT ('New')
    );
END
GO
