-- Allotment schema, version 3: accounts, the imports of their statements, records with their shares, and record rules.
-- Run once against a database at version 2, for example:
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\003-records.sql
-- The script is one batch in one transaction: it applies completely or not at all.
-- An amount is decimal(19,4), in its account's currency: above zero for money in and below it for money out.

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID(N'dbo.SchemaVersions') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 2)
    THROW 50000, N'Schema version 2 is missing: run 002-pools-and-plan.sql first.', 1;

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 3)
    THROW 50000, N'Schema version 3 is already applied.', 1;

BEGIN TRANSACTION;

-- An account of a pool at a bank: a current account, a savings account or a card. Of its number only the last
-- four digits are kept. OpeningBalance is what it held before the first of its records, in its own currency,
-- so what it holds now is that and the sum of its records.
CREATE TABLE dbo.Accounts
(
    Id             int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Accounts PRIMARY KEY,
    PoolId         int               NOT NULL CONSTRAINT FK_Accounts_Pools REFERENCES dbo.Pools (Id) ON DELETE CASCADE,
    Name           nvarchar(200)     NOT NULL,
    Currency       char(3)           NOT NULL,
    NumberEnd      char(4)           NULL CONSTRAINT CK_Accounts_NumberEnd CHECK (NumberEnd LIKE '[0-9][0-9][0-9][0-9]'),
    OpeningBalance decimal(19,4)     NOT NULL CONSTRAINT DF_Accounts_OpeningBalance DEFAULT 0,
    Position       int               NOT NULL CONSTRAINT DF_Accounts_Position DEFAULT 0,
    CreatedAt      datetime2(3)      NOT NULL
);

CREATE INDEX IX_Accounts_PoolId ON dbo.Accounts (PoolId);

-- One reading of a statement file into an account: who read it, with which bank's reader, how many rows the
-- file had and how many of them were new, and the days the file covers. The file itself is not kept.
-- An import stays when its user goes, with nobody's name on it.
CREATE TABLE dbo.StatementImports
(
    Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_StatementImports PRIMARY KEY,
    AccountId  int               NOT NULL CONSTRAINT FK_StatementImports_Accounts REFERENCES dbo.Accounts (Id) ON DELETE CASCADE,
    UserId     int               NULL CONSTRAINT FK_StatementImports_Users REFERENCES dbo.Users (Id) ON DELETE SET NULL,
    Reader     nvarchar(100)     NOT NULL,
    RowsRead   int               NOT NULL CONSTRAINT CK_StatementImports_RowsRead CHECK (RowsRead >= 0),
    RowsNew    int               NOT NULL,
    FirstDate  date              NULL,
    LastDate   date              NULL,
    ImportedAt datetime2(3)      NOT NULL,
    CONSTRAINT CK_StatementImports_RowsNew CHECK (RowsNew >= 0 AND RowsNew <= RowsRead)
);

CREATE INDEX IX_StatementImports_AccountId ON dbo.StatementImports (AccountId);
CREATE INDEX IX_StatementImports_UserId ON dbo.StatementImports (UserId) WHERE UserId IS NOT NULL;

-- One row of an account: what really came in or went out on a day. A record that was read from a statement
-- has its import and RowKey, a hash of the statement's row that says the row was read before; one typed by hand
-- has neither. Explanation says what the record is: nothing yet, the payment of a planned line, an amount
-- given to plots by its shares, the pool's income, or a transfer between the user's own accounts.
-- A record goes with its account. It does not go with its import or its planned line in the database, since
-- a second cascading path from Accounts or from Pools is refused: the code sees to both.
CREATE TABLE dbo.Records
(
    Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Records PRIMARY KEY,
    AccountId     int               NOT NULL CONSTRAINT FK_Records_Accounts REFERENCES dbo.Accounts (Id) ON DELETE CASCADE,
    ImportId      int               NULL CONSTRAINT FK_Records_StatementImports REFERENCES dbo.StatementImports (Id),
    [Date]        date              NOT NULL,
    Description   nvarchar(500)     NOT NULL,
    BankType      nvarchar(100)     NULL,
    Amount        decimal(19,4)     NOT NULL,
    Balance       decimal(19,4)     NULL,
    Note          nvarchar(500)     NULL,
    RowKey        char(64)          NULL,
    Explanation   nvarchar(20)      NOT NULL CONSTRAINT CK_Records_Explanation CHECK (Explanation IN (N'None', N'Line', N'Plots', N'Income', N'Transfer')),
    PlannedLineId int               NULL CONSTRAINT FK_Records_PlannedLines REFERENCES dbo.PlannedLines (Id),
    CreatedAt     datetime2(3)      NOT NULL,
    CONSTRAINT CK_Records_PlannedLineId CHECK (
        (Explanation = N'Line' AND PlannedLineId IS NOT NULL)
        OR (Explanation <> N'Line' AND PlannedLineId IS NULL))
);

CREATE INDEX IX_Records_AccountId_Date ON dbo.Records (AccountId, [Date]);
CREATE INDEX IX_Records_ImportId ON dbo.Records (ImportId) WHERE ImportId IS NOT NULL;
CREATE INDEX IX_Records_PlannedLineId ON dbo.Records (PlannedLineId) WHERE PlannedLineId IS NOT NULL;

-- Finds what was read before. Two payments that look alike have the same key, so it is not unique.
CREATE INDEX IX_Records_AccountId_RowKey ON dbo.Records (AccountId, RowKey) WHERE RowKey IS NOT NULL;

-- The part of a record that is given to one plot, which can be a plot of another pool: its parts over the
-- parts of all the record's shares. A share goes with its record, and the code deletes it before its plot,
-- as it does a planned line's share.
CREATE TABLE dbo.RecordShares
(
    RecordId int          NOT NULL CONSTRAINT FK_RecordShares_Records REFERENCES dbo.Records (Id) ON DELETE CASCADE,
    PlotId   int          NOT NULL CONSTRAINT FK_RecordShares_Plots REFERENCES dbo.Plots (Id),
    Parts    decimal(9,4) NOT NULL CONSTRAINT CK_RecordShares_Parts CHECK (Parts > 0),
    CONSTRAINT PK_RecordShares PRIMARY KEY (RecordId, PlotId)
);

CREATE INDEX IX_RecordShares_PlotId ON dbo.RecordShares (PlotId);

-- A pool's memory of where a description goes: a record whose description contains the text, of money in, of
-- money out or of either, is explained as the rule says. A rule that leads to a planned line or to a plot is
-- deleted by the code before the line or the plot is.
CREATE TABLE dbo.RecordRules
(
    Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_RecordRules PRIMARY KEY,
    PoolId        int               NOT NULL CONSTRAINT FK_RecordRules_Pools REFERENCES dbo.Pools (Id) ON DELETE CASCADE,
    [Contains]    nvarchar(200)     NOT NULL CONSTRAINT CK_RecordRules_Contains CHECK (LEN([Contains]) > 0),
    Direction     nvarchar(20)      NOT NULL CONSTRAINT CK_RecordRules_Direction CHECK (Direction IN (N'Any', N'In', N'Out')),
    Explanation   nvarchar(20)      NOT NULL CONSTRAINT CK_RecordRules_Explanation CHECK (Explanation IN (N'Line', N'Plots', N'Income', N'Transfer')),
    PlannedLineId int               NULL CONSTRAINT FK_RecordRules_PlannedLines REFERENCES dbo.PlannedLines (Id),
    PlotId        int               NULL CONSTRAINT FK_RecordRules_Plots REFERENCES dbo.Plots (Id),
    Position      int               NOT NULL CONSTRAINT DF_RecordRules_Position DEFAULT 0,
    CONSTRAINT CK_RecordRules_LeadsTo CHECK (
        (Explanation = N'Line' AND PlannedLineId IS NOT NULL AND PlotId IS NULL)
        OR (Explanation = N'Plots' AND PlotId IS NOT NULL AND PlannedLineId IS NULL)
        OR (Explanation IN (N'Income', N'Transfer') AND PlannedLineId IS NULL AND PlotId IS NULL))
);

CREATE INDEX IX_RecordRules_PoolId ON dbo.RecordRules (PoolId);
CREATE INDEX IX_RecordRules_PlannedLineId ON dbo.RecordRules (PlannedLineId) WHERE PlannedLineId IS NOT NULL;
CREATE INDEX IX_RecordRules_PlotId ON dbo.RecordRules (PlotId) WHERE PlotId IS NOT NULL;

INSERT INTO dbo.SchemaVersions (Version) VALUES (3);

COMMIT TRANSACTION;