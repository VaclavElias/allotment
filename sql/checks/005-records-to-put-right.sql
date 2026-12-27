-- The records that 005-bank-accounts-and-versions.sql changes, listed before it is run. It changes nothing.
-- Run against a database at version 4, for example:
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -W -i sql\checks\005-records-to-put-right.sql
-- Each record is there once, with what it is said to be now, the planned line it pays where it has one, and
-- what the script makes of it: what a record of its amount starts as. A database with none answers with no row.

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.SchemaVersions') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 4)
    OR EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 5)
    THROW 50000, N'This lists what script 005 would change: run it against a database at version 4.', 1;

SELECT
    record.Id,
    pool.Name AS Pool,
    account.Name AS Account,
    record.[Date],
    record.Description,
    record.Amount,
    record.Explanation AS SaidToBe,
    line.Name AS PaysLine,
    line.Kind AS LineIs,
    CASE WHEN record.Amount > 0 THEN N'Income' ELSE N'None' END AS Becomes,
    CASE
        WHEN record.Explanation = N'Line' THEN N'its line does not fit the sign of its amount'
        WHEN record.Explanation = N'None' THEN N'money in starts as income'
        ELSE N'only money in is income'
    END AS Because
FROM dbo.Records AS record
JOIN dbo.Accounts AS account ON account.Id = record.AccountId
JOIN dbo.Pools AS pool ON pool.Id = account.PoolId
LEFT JOIN dbo.PlannedLines AS line ON line.Id = record.PlannedLineId
WHERE (record.Explanation = N'Line' AND line.Kind <> CASE WHEN record.Amount > 0 THEN N'Income' ELSE N'Commitment' END)
    OR (record.Explanation = N'None' AND record.Amount > 0)
    OR (record.Explanation = N'Income' AND record.Amount <= 0)
ORDER BY pool.Name, account.Name, record.[Date], record.Id;