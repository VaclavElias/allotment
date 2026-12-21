-- Allotment schema, version 2: pools with their members and invitations, plots, planned lines with their shares,
-- allotment rules, and exchange rates.
-- Run once against a database at version 1, for example:
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -d Allotment -I -b -i sql\002-pools-and-plan.sql
-- The script is one batch in one transaction: it applies completely or not at all.
-- An amount is decimal(19,4) and keeps its own currency, an ISO 4217 code. A month is the date of its first day.

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID(N'dbo.SchemaVersions') IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 1)
    THROW 50000, N'Schema version 1 is missing: run 001-initial.sql first.', 1;

IF EXISTS (SELECT 1 FROM dbo.SchemaVersions WHERE Version = 2)
    THROW 50000, N'Schema version 2 is already applied.', 1;

BEGIN TRANSACTION;

-- A set of finances kept apart. StartsOn is the month its plan starts in, and OpeningRemainder what it has
-- unallotted at the start of that month. A pool does not go with its owner in the database: SQL Server allows
-- one cascading path to PoolMembers, and that is the member's own.
CREATE TABLE dbo.Pools
(
    Id               int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Pools PRIMARY KEY,
    OwnerId          int               NOT NULL CONSTRAINT FK_Pools_Users REFERENCES dbo.Users (Id),
    Name             nvarchar(200)     NOT NULL,
    Currency         char(3)           NOT NULL,
    Colour           nvarchar(20)      NULL,
    StartsOn         date              NOT NULL CONSTRAINT CK_Pools_StartsOn CHECK (DAY(StartsOn) = 1),
    OpeningRemainder decimal(19,4)     NOT NULL CONSTRAINT DF_Pools_OpeningRemainder DEFAULT 0,
    Position         int               NOT NULL CONSTRAINT DF_Pools_Position DEFAULT 0,
    CreatedAt        datetime2(3)      NOT NULL
);

CREATE INDEX IX_Pools_OwnerId ON dbo.Pools (OwnerId);

-- The users a pool is shared with. Its owner stays Pools.OwnerId and has no row here.
-- Position is the member's own place for the pool among their pools, as Pools.Position is the owner's.
CREATE TABLE dbo.PoolMembers
(
    PoolId   int          NOT NULL CONSTRAINT FK_PoolMembers_Pools REFERENCES dbo.Pools (Id) ON DELETE CASCADE,
    UserId   int          NOT NULL CONSTRAINT FK_PoolMembers_Users REFERENCES dbo.Users (Id) ON DELETE CASCADE,
    Role     nvarchar(20) NOT NULL CONSTRAINT CK_PoolMembers_Role CHECK (Role IN (N'Editor', N'Viewer')),
    Position int          NOT NULL CONSTRAINT DF_PoolMembers_Position DEFAULT 0,
    AddedAt  datetime2(3) NOT NULL,
    CONSTRAINT PK_PoolMembers PRIMARY KEY (PoolId, UserId)
);

CREATE INDEX IX_PoolMembers_UserId ON dbo.PoolMembers (UserId);

-- Only the SHA-256 hash of the link's token is kept, so the table gives nobody a link that works.
-- An invitation that is accepted or taken back is deleted; one past ExpiresAt is refused.
CREATE TABLE dbo.PoolInvitations
(
    Id        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PoolInvitations PRIMARY KEY,
    PoolId    int               NOT NULL CONSTRAINT FK_PoolInvitations_Pools REFERENCES dbo.Pools (Id) ON DELETE CASCADE,
    TokenHash binary(32)        NOT NULL CONSTRAINT UX_PoolInvitations_TokenHash UNIQUE,
    Role      nvarchar(20)      NOT NULL CONSTRAINT CK_PoolInvitations_Role CHECK (Role IN (N'Editor', N'Viewer')),
    CreatedAt datetime2(3)      NOT NULL,
    ExpiresAt datetime2(3)      NOT NULL
);

CREATE INDEX IX_PoolInvitations_PoolId ON dbo.PoolInvitations (PoolId);

-- A purpose inside a pool. StartsOn is its first month and OpeningBalance what it holds at the start of it,
-- in the pool's currency. A plot that saves towards something has a target and the month to reach it by.
CREATE TABLE dbo.Plots
(
    Id             int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Plots PRIMARY KEY,
    PoolId         int               NOT NULL CONSTRAINT FK_Plots_Pools REFERENCES dbo.Pools (Id) ON DELETE CASCADE,
    Name           nvarchar(200)     NOT NULL,
    Colour         nvarchar(20)      NULL,
    StartsOn       date              NOT NULL CONSTRAINT CK_Plots_StartsOn CHECK (DAY(StartsOn) = 1),
    OpeningBalance decimal(19,4)     NOT NULL CONSTRAINT DF_Plots_OpeningBalance DEFAULT 0,
    Target         decimal(19,4)     NULL,
    TargetMonth    date              NULL CONSTRAINT CK_Plots_TargetMonth CHECK (DAY(TargetMonth) = 1),
    Position       int               NOT NULL CONSTRAINT DF_Plots_Position DEFAULT 0,
    CreatedAt      datetime2(3)      NOT NULL,
    CONSTRAINT CK_Plots_Target CHECK ((Target IS NULL AND TargetMonth IS NULL) OR (Target > 0 AND TargetMonth IS NOT NULL))
);

CREATE INDEX IX_Plots_PoolId ON dbo.Plots (PoolId);

-- An amount expected on a schedule: an income into its pool, or a commitment out of the plots of its shares.
-- It falls on StartsOn and then every IntervalMonths months, 0 for once, until EndsOn when it has one.
CREATE TABLE dbo.PlannedLines
(
    Id             int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PlannedLines PRIMARY KEY,
    PoolId         int               NOT NULL CONSTRAINT FK_PlannedLines_Pools REFERENCES dbo.Pools (Id) ON DELETE CASCADE,
    Kind           nvarchar(20)      NOT NULL CONSTRAINT CK_PlannedLines_Kind CHECK (Kind IN (N'Income', N'Commitment')),
    Name           nvarchar(200)     NOT NULL,
    Amount         decimal(19,4)     NOT NULL CONSTRAINT CK_PlannedLines_Amount CHECK (Amount >= 0),
    Currency       char(3)           NOT NULL,
    StartsOn       date              NOT NULL,
    IntervalMonths int               NOT NULL CONSTRAINT CK_PlannedLines_IntervalMonths CHECK (IntervalMonths >= 0),
    EndsOn         date              NULL,
    CreatedAt      datetime2(3)      NOT NULL
);

CREATE INDEX IX_PlannedLines_PoolId ON dbo.PlannedLines (PoolId);

-- The part of a commitment that goes out of one plot, which can be a plot of another pool: its parts over the
-- parts of all the line's shares. A share goes with its line. It does not go with its plot in the database,
-- since a second cascading path from Pools is refused: the code deletes it before the plot.
CREATE TABLE dbo.PlannedLineShares
(
    PlannedLineId int          NOT NULL CONSTRAINT FK_PlannedLineShares_PlannedLines REFERENCES dbo.PlannedLines (Id) ON DELETE CASCADE,
    PlotId        int          NOT NULL CONSTRAINT FK_PlannedLineShares_Plots REFERENCES dbo.Plots (Id),
    Parts         decimal(9,4) NOT NULL CONSTRAINT CK_PlannedLineShares_Parts CHECK (Parts > 0),
    CONSTRAINT PK_PlannedLineShares PRIMARY KEY (PlannedLineId, PlotId)
);

CREATE INDEX IX_PlannedLineShares_PlotId ON dbo.PlannedLineShares (PlotId);

-- What a pool gives a plot each month, from FromMonth to UntilMonth when it has one; the plot can be of another
-- pool. A rule goes with the pool it takes from, and the code deletes it before its plot, as it does a share.
CREATE TABLE dbo.AllotmentRules
(
    Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AllotmentRules PRIMARY KEY,
    PoolId     int               NOT NULL CONSTRAINT FK_AllotmentRules_Pools REFERENCES dbo.Pools (Id) ON DELETE CASCADE,
    PlotId     int               NOT NULL CONSTRAINT FK_AllotmentRules_Plots REFERENCES dbo.Plots (Id),
    Kind       nvarchar(20)      NOT NULL CONSTRAINT CK_AllotmentRules_Kind CHECK (Kind IN (N'Needs', N'Fixed', N'Percentage', N'Target')),
    Amount     decimal(19,4)     NULL,
    Currency   char(3)           NULL,
    Percentage decimal(7,4)      NULL,
    FromMonth  date              NOT NULL CONSTRAINT CK_AllotmentRules_FromMonth CHECK (DAY(FromMonth) = 1),
    UntilMonth date              NULL CONSTRAINT CK_AllotmentRules_UntilMonth CHECK (DAY(UntilMonth) = 1),
    Position   int               NOT NULL CONSTRAINT DF_AllotmentRules_Position DEFAULT 0,
    CONSTRAINT CK_AllotmentRules_KindValues CHECK (
        (Kind = N'Fixed' AND Amount > 0 AND Currency IS NOT NULL AND Percentage IS NULL)
        OR (Kind = N'Percentage' AND Percentage > 0 AND Percentage <= 100 AND Amount IS NULL AND Currency IS NULL)
        OR (Kind IN (N'Needs', N'Target') AND Amount IS NULL AND Currency IS NULL AND Percentage IS NULL))
);

CREATE INDEX IX_AllotmentRules_PoolId ON dbo.AllotmentRules (PoolId);
CREATE INDEX IX_AllotmentRules_PlotId ON dbo.AllotmentRules (PlotId);

-- A plot has one rule that gives it what its commitments need, at most.
CREATE UNIQUE INDEX UX_AllotmentRules_Needs ON dbo.AllotmentRules (PlotId) WHERE Kind = N'Needs';

-- The reference rates of a day, the same for everybody: the units of a currency that one euro buys.
CREATE TABLE dbo.ExchangeRates
(
    [Date]   date          NOT NULL,
    Currency char(3)       NOT NULL,
    Rate     decimal(18,8) NOT NULL CONSTRAINT CK_ExchangeRates_Rate CHECK (Rate > 0),
    CONSTRAINT PK_ExchangeRates PRIMARY KEY ([Date], Currency)
);

-- A user's own rate for a currency, in the same units, which their projection uses in place of the latest.
CREATE TABLE dbo.PlanningRates
(
    UserId   int           NOT NULL CONSTRAINT FK_PlanningRates_Users REFERENCES dbo.Users (Id) ON DELETE CASCADE,
    Currency char(3)       NOT NULL,
    Rate     decimal(18,8) NOT NULL CONSTRAINT CK_PlanningRates_Rate CHECK (Rate > 0),
    CONSTRAINT PK_PlanningRates PRIMARY KEY (UserId, Currency)
);

INSERT INTO dbo.SchemaVersions (Version) VALUES (2);

COMMIT TRANSACTION;