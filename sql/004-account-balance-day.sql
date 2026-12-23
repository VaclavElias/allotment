-- Allotment schema, version 4: what an account holds is said for a day.
-- Run once against a database at version 3, for example:
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\004-account-balance-day.sql
-- The script is one batch in one transaction: it applies completely or not at all. It says "Caution: Changing
-- any part of an object name could break scripts and stored procedures." twice, for the two names it changes,
-- which is not an error.
-- OpeningBalance, what an account held before the first of its records, becomes StatedBalance, what it held
-- at the end of StatedOn: what it holds now is that and the records of the days after. A record of an earlier
-- day, typed in or read from a statement later, is in it already and no longer moves it.

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID(N'dbo.SchemaVersions') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 3)
    THROW 50000, N'Schema version 3 is missing: run 003-records.sql first.', 1;

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 4)
    THROW 50000, N'Schema version 4 is already applied.', 1;

BEGIN TRANSACTION;

DECLARE @today date = CAST(SYSDATETIME() AS date);

ALTER TABLE dbo.Accounts ADD StatedOn date NULL;

-- An account goes on holding what it held: that is said for today, or for the day of its last record where
-- that is later, so every record it has is in it. The column is new in this batch, so the statements that
-- name it are run as text.
EXEC sys.sp_executesql N'
    UPDATE account
    SET OpeningBalance = account.OpeningBalance + ISNULL(held.Total, 0),
        StatedOn = CASE WHEN held.LastDate > @today THEN held.LastDate ELSE @today END
    FROM dbo.Accounts AS account
    OUTER APPLY
    (
        SELECT SUM(record.Amount) AS Total, MAX(record.[Date]) AS LastDate
        FROM dbo.Records AS record
        WHERE record.AccountId = account.Id
    ) AS held;

    ALTER TABLE dbo.Accounts ALTER COLUMN StatedOn date NOT NULL;',
    N'@today date',
    @today = @today;

EXEC sys.sp_rename N'dbo.Accounts.OpeningBalance', N'StatedBalance', N'COLUMN';
EXEC sys.sp_rename N'dbo.DF_Accounts_OpeningBalance', N'DF_Accounts_StatedBalance', N'OBJECT';

INSERT INTO dbo.SchemaVersions (Version) VALUES (4);

COMMIT TRANSACTION;