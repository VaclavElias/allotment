using Microsoft.Data.SqlClient;

namespace Allotment.Tests.Database;

/// <summary>
/// Script 004 changes rows that exist, which a database built empty from the scripts does not show: here it is
/// run over accounts with records, in a database of its own.
/// </summary>
public class AccountBalanceDayScriptTests
{
    private const int Version = 4;

    // Three accounts at version 3: one with a record to come, one with a record of the past and one with none.
    private const string MadeUpRows = """
        INSERT INTO dbo.Users (DisplayName, Email, CreatedAt) VALUES (N'script owner', N'script-owner@example.com', SYSUTCDATETIME());
        DECLARE @user int = SCOPE_IDENTITY();

        INSERT INTO dbo.Pools (OwnerId, Name, Currency, StartsOn, CreatedAt) VALUES (@user, N'Home', 'GBP', '2027-01-01', SYSUTCDATETIME());
        DECLARE @pool int = SCOPE_IDENTITY();

        INSERT INTO dbo.Accounts (PoolId, Name, Currency, OpeningBalance, CreatedAt) VALUES (@pool, N'With a record to come', 'GBP', 100, SYSUTCDATETIME());
        DECLARE @toCome int = SCOPE_IDENTITY();

        INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Explanation, CreatedAt) VALUES
            (@toCome, '2020-01-05', N'Salary', 50, N'Income', SYSUTCDATETIME()),
            (@toCome, '2099-01-01', N'Corner Grocer', -20.5, N'None', SYSUTCDATETIME());

        INSERT INTO dbo.Accounts (PoolId, Name, Currency, OpeningBalance, CreatedAt) VALUES (@pool, N'With a record of the past', 'GBP', -10, SYSUTCDATETIME());
        DECLARE @past int = SCOPE_IDENTITY();

        INSERT INTO dbo.Records (AccountId, [Date], Description, Amount, Explanation, CreatedAt) VALUES (@past, '2020-03-01', N'River Cafe', -5, N'None', SYSUTCDATETIME());

        INSERT INTO dbo.Accounts (PoolId, Name, Currency, OpeningBalance, CreatedAt) VALUES (@pool, N'With no record', 'GBP', 75, SYSUTCDATETIME());
        """;

    [Fact]
    public async Task AnAccount_GoesOnHoldingWhatItHeld_SaidForTodayOrForTheDayOfItsLastRecord()
    {
        var token = TestContext.Current.CancellationToken;
        await using var database = await DatabaseFixture.AtVersionAsync(Version - 1);

        await database.ExecuteAsync(MadeUpRows);
        var before = DateOnly.FromDateTime(DateTime.Now);

        await database.UpgradeAsync(Version);

        var accounts = await AccountsAsync(database.ConnectionString, token);
        var today = DateOnly.FromDateTime(DateTime.Now);

        accounts["With a record to come"].Should().Be((129.5m, new DateOnly(2099, 1, 1)));
        accounts["With a record of the past"].Balance.Should().Be(-15m);
        accounts["With a record of the past"].On.Should().BeOnOrAfter(before).And.BeOnOrBefore(today);
        accounts["With no record"].Balance.Should().Be(75m);
        accounts["With no record"].On.Should().BeOnOrAfter(before).And.BeOnOrBefore(today);

        var again = () => database.RunScriptAsync(Version);

        (await again.Should().ThrowAsync<SqlException>()).WithMessage("*version 4 is already applied*");
    }

    private static async Task<Dictionary<string, (decimal Balance, DateOnly On)>> AccountsAsync(string connectionString, CancellationToken token)
    {
        var accounts = new Dictionary<string, (decimal Balance, DateOnly On)>();

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);

        await using var command = new SqlCommand("SELECT Name, StatedBalance, StatedOn FROM dbo.Accounts", connection);
        await using var reader = await command.ExecuteReaderAsync(token);

        while (await reader.ReadAsync(token))
        {
            accounts[reader.GetString(0)] = (reader.GetDecimal(1), DateOnly.FromDateTime(reader.GetDateTime(2)));
        }

        return accounts;
    }
}