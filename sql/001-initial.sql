-- Allotment schema, version 1: users, their logins and settings, and the Data Protection key store.
-- Run once against an empty database, for example:
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\001-initial.sql
-- The script is one batch in one transaction: it applies completely or not at all.

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID(N'dbo.SchemaVersions') IS NOT NULL
    THROW 50000, N'Schema version 1 is already applied: dbo.SchemaVersions exists.', 1;

BEGIN TRANSACTION;

CREATE TABLE dbo.SchemaVersions
(
    Version   int          NOT NULL CONSTRAINT PK_SchemaVersions PRIMARY KEY,
    AppliedAt datetime2(3) NOT NULL CONSTRAINT DF_SchemaVersions_AppliedAt DEFAULT SYSUTCDATETIME()
);

-- Settings is the user's settings as one JSON object, so a new setting needs no script.
CREATE TABLE dbo.Users
(
    Id          int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    DisplayName nvarchar(200)     NOT NULL,
    Email       nvarchar(320)     NOT NULL,
    AvatarUrl   nvarchar(2000)    NULL,
    CreatedAt   datetime2(3)      NOT NULL,
    Settings    nvarchar(max)     NOT NULL CONSTRAINT DF_Users_Settings DEFAULT N'{}'
);

-- One row per external sign-in; the key is the provider's own subject, never the email address.
CREATE TABLE dbo.UserLogins
(
    Provider    nvarchar(50)  NOT NULL,
    ProviderKey nvarchar(200) NOT NULL,
    UserId      int           NOT NULL CONSTRAINT FK_UserLogins_Users REFERENCES dbo.Users (Id) ON DELETE CASCADE,
    CONSTRAINT PK_UserLogins PRIMARY KEY (Provider, ProviderKey)
);

CREATE INDEX IX_UserLogins_UserId ON dbo.UserLogins (UserId);

-- ASP.NET Core Data Protection keys, in the shape its EF Core key store expects.
CREATE TABLE dbo.DataProtectionKeys
(
    Id           int IDENTITY(1,1) NOT NULL CONSTRAINT PK_DataProtectionKeys PRIMARY KEY,
    FriendlyName nvarchar(max)     NULL,
    Xml          nvarchar(max)     NULL
);

INSERT INTO dbo.SchemaVersions (Version) VALUES (1);

COMMIT TRANSACTION;