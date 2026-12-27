-- What a database at version 4 held, written as the application of that version wrote it, with made-up figures.
-- The tests of an upgrade (UpgradeTests) build a database from the scripts up to 004, run this, and then run
-- the later scripts. Never change it to suit a later script: it stands for rows that are there already, and
-- the script is what has to cope with them. Whatever else a script must meet goes in that script's own test,
-- as SQL of its own. It is one batch, so that a test sends it as one command.
--
-- Ann owns Home, in pounds, and Cottage, in euros. Ben owns Garden, is an editor of Home and a viewer of
-- Cottage, and has the pools in an order of his own: Home first, then Garden, and Cottage last. The insurance,
-- a commitment of Home, goes out of a plot of Home and of one of Cottage, which Ben sees and may not change.
-- The last five records of Current are as only a fault left them: money in that is "not explained", money out
-- that is "income", and a record that pays a line of the other kind.

SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @day datetime2(3) = '2026-12-01T09:00:00';

-- Ben never chose anything: his settings are the empty object that every user starts with.
INSERT INTO dbo.Users (DisplayName, Email, AvatarUrl, CreatedAt, Settings)
VALUES (N'Ann', N'ann@example.com', N'https://example.com/ann.png', @day, N'{"PrimaryColour":"Leaf","Density":"Cosy","SummaryCurrency":"GBP","Season":"FirstSnow","ReduceMotion":true}');
DECLARE @ann int = SCOPE_IDENTITY();

INSERT INTO dbo.Users (DisplayName, Email, AvatarUrl, CreatedAt, Settings)
VALUES (N'Ben', N'ben@example.com', NULL, DATEADD(DAY, 1, @day), N'{}');
DECLARE @ben int = SCOPE_IDENTITY();

INSERT INTO dbo.UserLogins (Provider, ProviderKey, UserId)
VALUES (N'google', N'upgrade-ann', @ann), (N'microsoft', N'upgrade-ben', @ben);

INSERT INTO dbo.DataProtectionKeys (FriendlyName, Xml) VALUES (N'key-of-the-upgrade', N'<key id="made-up" />');

INSERT INTO dbo.Pools (OwnerId, Name, Currency, Colour, StartsOn, OpeningRemainder, Position, CreatedAt)
VALUES (@ann, N'Home', 'GBP', N'Leaf', '2026-01-01', 150, 2, @day);
DECLARE @home int = SCOPE_IDENTITY();

INSERT INTO dbo.Pools (OwnerId, Name, Currency, Colour, StartsOn, OpeningRemainder, Position, CreatedAt)
VALUES (@ann, N'Cottage', 'EUR', NULL, '2026-03-01', 0, 1, @day);
DECLARE @cottage int = SCOPE_IDENTITY();

INSERT INTO dbo.Pools (OwnerId, Name, Currency, Colour, StartsOn, OpeningRemainder, Position, CreatedAt)
VALUES (@ben, N'Garden', 'GBP', N'Park', '2026-06-01', 25.5, 2, DATEADD(DAY, 1, @day));
DECLARE @garden int = SCOPE_IDENTITY();

INSERT INTO dbo.PoolMembers (PoolId, UserId, Role, Position, AddedAt)
VALUES (@home, @ben, N'Editor', 1, DATEADD(DAY, 2, @day)), (@cottage, @ben, N'Viewer', 3, DATEADD(DAY, 2, @day));

-- A link that was handed out and not used yet.
INSERT INTO dbo.PoolInvitations (PoolId, TokenHash, Role, CreatedAt, ExpiresAt)
VALUES (@home, HASHBYTES('SHA2_256', N'a link that was handed out'), N'Viewer', DATEADD(DAY, 2, @day), DATEADD(DAY, 9, @day));

INSERT INTO dbo.Plots (PoolId, Name, Colour, StartsOn, OpeningBalance, Target, TargetMonth, Position, CreatedAt)
VALUES (@home, N'Bills', N'Sky', '2026-01-01', 200, NULL, NULL, 1, @day);
DECLARE @bills int = SCOPE_IDENTITY();

INSERT INTO dbo.Plots (PoolId, Name, Colour, StartsOn, OpeningBalance, Target, TargetMonth, Position, CreatedAt)
VALUES (@home, N'Food', NULL, '2026-01-01', 0, NULL, NULL, 2, @day);
DECLARE @food int = SCOPE_IDENTITY();

INSERT INTO dbo.Plots (PoolId, Name, Colour, StartsOn, OpeningBalance, Target, TargetMonth, Position, CreatedAt)
VALUES (@home, N'Holiday', N'Park', '2026-02-01', 40, 1200, '2027-06-01', 3, @day);
DECLARE @holiday int = SCOPE_IDENTITY();

INSERT INTO dbo.Plots (PoolId, Name, Colour, StartsOn, OpeningBalance, Target, TargetMonth, Position, CreatedAt)
VALUES (@cottage, N'Upkeep', NULL, '2026-03-01', 75, NULL, NULL, 1, @day);
DECLARE @upkeep int = SCOPE_IDENTITY();

INSERT INTO dbo.Plots (PoolId, Name, Colour, StartsOn, OpeningBalance, Target, TargetMonth, Position, CreatedAt)
VALUES (@garden, N'Seeds', NULL, '2026-06-01', 0, NULL, NULL, 1, DATEADD(DAY, 1, @day));
DECLARE @seeds int = SCOPE_IDENTITY();

INSERT INTO dbo.PlannedLines (PoolId, Kind, Name, Amount, Currency, StartsOn, IntervalMonths, EndsOn, CreatedAt)
VALUES (@home, N'Income', N'Salary', 2000, 'GBP', '2026-01-25', 1, NULL, @day);
DECLARE @salary int = SCOPE_IDENTITY();

INSERT INTO dbo.PlannedLines (PoolId, Kind, Name, Amount, Currency, StartsOn, IntervalMonths, EndsOn, CreatedAt)
VALUES (@home, N'Commitment', N'Rent', 800, 'GBP', '2026-01-01', 1, NULL, @day);
DECLARE @rent int = SCOPE_IDENTITY();

INSERT INTO dbo.PlannedLines (PoolId, Kind, Name, Amount, Currency, StartsOn, IntervalMonths, EndsOn, CreatedAt)
VALUES (@home, N'Commitment', N'Insurance', 240, 'GBP', '2026-04-10', 12, '2030-04-10', @day);
DECLARE @insurance int = SCOPE_IDENTITY();

INSERT INTO dbo.PlannedLines (PoolId, Kind, Name, Amount, Currency, StartsOn, IntervalMonths, EndsOn, CreatedAt)
VALUES (@cottage, N'Commitment', N'Council', 60, 'EUR', '2026-03-05', 1, NULL, @day);
DECLARE @council int = SCOPE_IDENTITY();

INSERT INTO dbo.PlannedLines (PoolId, Kind, Name, Amount, Currency, StartsOn, IntervalMonths, EndsOn, CreatedAt)
VALUES (@garden, N'Commitment', N'Compost', 10, 'GBP', '2026-06-15', 0, NULL, DATEADD(DAY, 1, @day));
DECLARE @compost int = SCOPE_IDENTITY();

-- The insurance is divided two to one between a plot of Home and one of Cottage.
INSERT INTO dbo.PlannedLineShares (PlannedLineId, PlotId, Parts)
VALUES (@rent, @bills, 1), (@insurance, @bills, 2), (@insurance, @upkeep, 1), (@council, @upkeep, 1), (@compost, @seeds, 1);

INSERT INTO dbo.AllotmentRules (PoolId, PlotId, Kind, Amount, Currency, Percentage, FromMonth, UntilMonth, Position)
VALUES
    (@home, @bills, N'Needs', NULL, NULL, NULL, '2026-01-01', NULL, 1),
    (@home, @food, N'Fixed', 300, 'GBP', NULL, '2026-01-01', '2027-12-01', 2),
    (@home, @holiday, N'Target', NULL, NULL, NULL, '2026-02-01', NULL, 3),
    (@home, @upkeep, N'Percentage', NULL, NULL, 12.5, '2026-03-01', NULL, 4),
    (@cottage, @upkeep, N'Needs', NULL, NULL, NULL, '2026-03-01', NULL, 1);

INSERT INTO dbo.ExchangeRates ([Date], Currency, Rate)
VALUES ('2026-11-30', 'GBP', 0.86), ('2026-12-01', 'GBP', 0.8525), ('2026-12-01', 'CZK', 25.3);

INSERT INTO dbo.PlanningRates (UserId, Currency, Rate) VALUES (@ann, 'GBP', 0.85);

INSERT INTO dbo.Accounts (PoolId, Name, Currency, NumberEnd, StatedBalance, Position, CreatedAt, StatedOn)
VALUES (@home, N'Current', 'GBP', '1234', 512.3, 1, @day, '2026-12-20');
DECLARE @current int = SCOPE_IDENTITY();

INSERT INTO dbo.Accounts (PoolId, Name, Currency, NumberEnd, StatedBalance, Position, CreatedAt, StatedOn)
VALUES (@home, N'Savings', 'GBP', NULL, 3000, 2, @day, '2026-12-01');
DECLARE @savings int = SCOPE_IDENTITY();

INSERT INTO dbo.Accounts (PoolId, Name, Currency, NumberEnd, StatedBalance, Position, CreatedAt, StatedOn)
VALUES (@cottage, N'Euro account', 'EUR', '9876', -40, 1, @day, '2026-12-01');
DECLARE @euro int = SCOPE_IDENTITY();

INSERT INTO dbo.Accounts (PoolId, Name, Currency, NumberEnd, StatedBalance, Position, CreatedAt, StatedOn)
VALUES (@garden, N'Garden money', 'GBP', NULL, 12, 1, DATEADD(DAY, 1, @day), '2026-12-02');
DECLARE @gardenMoney int = SCOPE_IDENTITY();

-- One statement Ann read, and one read by a user who is gone since.
INSERT INTO dbo.StatementImports (AccountId, UserId, Reader, RowsRead, RowsNew, FirstDate, LastDate, ImportedAt)
VALUES (@current, @ann, N'Made-up bank', 4, 3, '2026-11-25', '2026-12-03', DATEADD(DAY, 3, @day));
DECLARE @statement int = SCOPE_IDENTITY();

INSERT INTO dbo.StatementImports (AccountId, UserId, Reader, RowsRead, RowsNew, FirstDate, LastDate, ImportedAt)
VALUES (@euro, NULL, N'Made-up bank', 1, 1, '2026-12-05', '2026-12-05', DATEADD(DAY, 5, @day));
DECLARE @oldStatement int = SCOPE_IDENTITY();

-- What a statement said: each has the key of its row and what the account held after it.
INSERT INTO dbo.Records (AccountId, ImportId, [Date], Description, BankType, Amount, Balance, Note, RowKey, Explanation, PlannedLineId, CreatedAt)
VALUES (@current, @statement, '2026-11-25', N'ACME LTD SALARY', N'BGC', 2000, 2500, NULL, REPLICATE('a', 64), N'Line', @salary, DATEADD(DAY, 3, @day));

INSERT INTO dbo.Records (AccountId, ImportId, [Date], Description, BankType, Amount, Balance, Note, RowKey, Explanation, PlannedLineId, CreatedAt)
VALUES (@current, @statement, '2026-12-01', N'HILL LETTINGS', N'DD', -800, 1700, N'December', REPLICATE('b', 64), N'Line', @rent, DATEADD(DAY, 3, @day));

INSERT INTO dbo.Records (AccountId, ImportId, [Date], Description, BankType, Amount, Balance, Note, RowKey, Explanation, PlannedLineId, CreatedAt)
VALUES (@current, @statement, '2026-12-03', N'CORNER GROCER', N'DEB', -45.2, 1654.8, NULL, REPLICATE('c', 64), N'Plots', NULL, DATEADD(DAY, 3, @day));
DECLARE @grocer int = SCOPE_IDENTITY();

INSERT INTO dbo.Records (AccountId, ImportId, [Date], Description, BankType, Amount, Balance, Note, RowKey, Explanation, PlannedLineId, CreatedAt)
VALUES (@euro, @oldStatement, '2026-12-05', N'VILLAGE HALL', NULL, -60, -40, NULL, REPLICATE('d', 64), N'Line', @council, DATEADD(DAY, 5, @day));

-- What was typed by hand, as each kind of record starts or was explained.
INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Note, Explanation, CreatedAt)
VALUES (@current, '2026-12-04', N'Cash machine', -30, NULL, N'None', DATEADD(DAY, 4, @day));

INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Note, Explanation, CreatedAt)
VALUES (@current, '2026-12-06', N'Sold the old bike', 12.5, N'Paid in cash', N'Income', DATEADD(DAY, 6, @day));

INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Note, Explanation, CreatedAt)
VALUES (@current, '2026-12-07', N'To savings', -100, NULL, N'Transfer', DATEADD(DAY, 7, @day));

INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Note, Explanation, CreatedAt)
VALUES (@savings, '2026-12-07', N'From current', 100, NULL, N'Transfer', DATEADD(DAY, 7, @day));

INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Note, Explanation, CreatedAt)
VALUES (@current, '2026-12-08', N'Grocer refund', 20, NULL, N'Plots', DATEADD(DAY, 8, @day));
DECLARE @refund int = SCOPE_IDENTITY();

INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Note, Explanation, CreatedAt)
VALUES (@current, '2026-12-09', N'Market stall', -60, NULL, N'Plots', DATEADD(DAY, 9, @day));
DECLARE @market int = SCOPE_IDENTITY();

INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Note, Explanation, CreatedAt)
VALUES (@gardenMoney, '2026-12-10', N'Seed shop', -8.75, NULL, N'Plots', DATEADD(DAY, 10, @day));
DECLARE @seedShop int = SCOPE_IDENTITY();

-- The market is divided two to one, and the others go to one plot.
INSERT INTO dbo.RecordShares (RecordId, PlotId, Parts)
VALUES (@grocer, @food, 1), (@refund, @food, 1), (@market, @food, 2), (@market, @bills, 1), (@seedShop, @seeds, 1);

-- What a fault left: money in whose line was deleted, a payment and a wage whose amount changed its sign
-- under the line, money that was typed as coming in and then turned, and money out that became money in.
INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Note, Explanation, PlannedLineId, CreatedAt)
VALUES
    (@current, '2026-12-11', N'Fault: money in, not explained', 35, NULL, N'None', NULL, DATEADD(DAY, 11, @day)),
    (@current, '2026-12-12', N'Fault: money in that pays a commitment', 800, N'Kept', N'Line', @rent, DATEADD(DAY, 12, @day)),
    (@current, '2026-12-13', N'Fault: money out that is an income''s', -15, NULL, N'Line', @salary, DATEADD(DAY, 13, @day)),
    (@current, '2026-12-14', N'Fault: money out that is income', -7, NULL, N'Income', NULL, DATEADD(DAY, 14, @day)),
    (@savings, '2026-12-15', N'Fault: interest, not explained', 1.25, NULL, N'None', NULL, DATEADD(DAY, 15, @day));

INSERT INTO dbo.RecordRules (PoolId, [Contains], Direction, Explanation, PlannedLineId, PlotId, Position)
VALUES
    (@home, N'grocer', N'Out', N'Plots', NULL, @food, 1),
    (@home, N'acme ltd', N'In', N'Line', @salary, NULL, 2),
    (@home, N'savings', N'Any', N'Transfer', NULL, NULL, 3),
    (@home, N'interest', N'In', N'Income', NULL, NULL, 4),
    (@garden, N'seed', N'Out', N'Plots', NULL, @seeds, 1);