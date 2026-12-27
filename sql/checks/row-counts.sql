-- How many rows every table holds, and the newest schema version: run before a script and after it, and set
-- the two answers side by side. It changes nothing and names no table, so it reads a database of any version:
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -W -i sql\checks\row-counts.sql
-- A script that renames a table shows it under its new name, with the rows it had.

SET NOCOUNT ON;

SELECT MAX(Version) AS SchemaVersion FROM dbo.SchemaVersions;

SELECT [table].name AS [Table], SUM(part.[rows]) AS [Rows]
FROM sys.tables AS [table]
JOIN sys.partitions AS part ON part.object_id = [table].object_id AND part.index_id IN (0, 1)
WHERE [table].is_ms_shipped = 0
GROUP BY [table].name
ORDER BY [table].name;