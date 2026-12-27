-- Allotment schema, version 5: the bank's account by its own name, a version on every row a dialog saves,
-- and the records that are not as a record starts put right.
-- Run once against a database at version 4, for example:
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\005-bank-accounts-and-versions.sql
-- The script is one batch in one transaction: it applies completely or not at all. It says "Caution: Changing
-- any part of an object name could break scripts and stored procedures." fourteen times, once for each name
-- it changes, which is not an error. The build that knows version 4 does not know BankAccounts and the build
-- that knows version 5 does not know Accounts: stop the application first, and start the new build after.
-- sql\checks\005-records-to-put-right.sql lists, and changes nothing, the records this script changes: run
-- it first. sql\checks\row-counts.sql counts the rows of every table, before and after.

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID(N'dbo.SchemaVersions') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 4)
    THROW 50000, N'Schema version 4 is missing: run 004-account-balance-day.sql first.', 1;

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 5)
    THROW 50000, N'Schema version 5 is already applied.', 1;

BEGIN TRANSACTION;

-- A record is open in one way: money in starts as the pool's income, and money out as not explained. A
-- planned line or a plot that was deleted, and an amount that changed its sign, left records that are neither
-- as they start nor as anybody said: each goes back to what a record of its amount starts as.

-- A line that does not fit the sign of the amount is taken off: an income is the line of money in, and a
-- commitment the line of money out.
UPDATE record
SET Explanation = CASE WHEN record.Amount > 0 THEN N'Income' ELSE N'None' END,
    PlannedLineId = NULL
FROM dbo.Records AS record
JOIN dbo.PlannedLines AS line ON line.Id = record.PlannedLineId
WHERE record.Explanation = N'Line'
    AND line.Kind <> CASE WHEN record.Amount > 0 THEN N'Income' ELSE N'Commitment' END;

-- Money in that is "not explained" is the income it starts as.
UPDATE dbo.Records SET Explanation = N'Income' WHERE Explanation = N'None' AND Amount > 0;

-- Money out that is "income" is not explained: only money in is income.
UPDATE dbo.Records SET Explanation = N'None' WHERE Explanation = N'Income' AND Amount <= 0;

-- "Account" alone is the signed-in user's. The bank's is BankAccount: the table, its keys and indexes, and
-- the columns that point at it.
EXEC sys.sp_rename N'dbo.Accounts', N'BankAccounts', N'OBJECT';
EXEC sys.sp_rename N'dbo.PK_Accounts', N'PK_BankAccounts', N'OBJECT';
EXEC sys.sp_rename N'dbo.FK_Accounts_Pools', N'FK_BankAccounts_Pools', N'OBJECT';
EXEC sys.sp_rename N'dbo.CK_Accounts_NumberEnd', N'CK_BankAccounts_NumberEnd', N'OBJECT';
EXEC sys.sp_rename N'dbo.DF_Accounts_StatedBalance', N'DF_BankAccounts_StatedBalance', N'OBJECT';
EXEC sys.sp_rename N'dbo.DF_Accounts_Position', N'DF_BankAccounts_Position', N'OBJECT';
EXEC sys.sp_rename N'dbo.BankAccounts.IX_Accounts_PoolId', N'IX_BankAccounts_PoolId', N'INDEX';

EXEC sys.sp_rename N'dbo.StatementImports.AccountId', N'BankAccountId', N'COLUMN';
EXEC sys.sp_rename N'dbo.FK_StatementImports_Accounts', N'FK_StatementImports_BankAccounts', N'OBJECT';
EXEC sys.sp_rename N'dbo.StatementImports.IX_StatementImports_AccountId', N'IX_StatementImports_BankAccountId', N'INDEX';

EXEC sys.sp_rename N'dbo.Records.AccountId', N'BankAccountId', N'COLUMN';
EXEC sys.sp_rename N'dbo.FK_Records_Accounts', N'FK_Records_BankAccounts', N'OBJECT';
EXEC sys.sp_rename N'dbo.Records.IX_Records_AccountId_Date', N'IX_Records_BankAccountId_Date', N'INDEX';
EXEC sys.sp_rename N'dbo.Records.IX_Records_AccountId_RowKey', N'IX_Records_BankAccountId_RowKey', N'INDEX';

-- A version the database writes with every change of a row, for a save that depends on what it read to
-- name: the planned line's is the first, and stands for the line with its parts.
ALTER TABLE dbo.Pools ADD Version rowversion NOT NULL;
ALTER TABLE dbo.Plots ADD Version rowversion NOT NULL;
ALTER TABLE dbo.PlannedLines ADD Version rowversion NOT NULL;
ALTER TABLE dbo.AllotmentRules ADD Version rowversion NOT NULL;
ALTER TABLE dbo.BankAccounts ADD Version rowversion NOT NULL;
ALTER TABLE dbo.Records ADD Version rowversion NOT NULL;
ALTER TABLE dbo.RecordRules ADD Version rowversion NOT NULL;

INSERT INTO dbo.SchemaVersions (Version) VALUES (5);

COMMIT TRANSACTION;