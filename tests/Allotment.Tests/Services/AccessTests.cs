namespace Allotment.Tests.Services;

/// <summary>
/// Who sees and who changes what. One pool has an owner, an editor and a viewer; a stranger owns another pool,
/// and a commitment, a rule and a record of the first reach into a plot of the stranger's.
/// </summary>
public class AccessTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    private static readonly DateTime _now = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Month _january = new(2027, 1);

    [Fact]
    public async Task APool_IsSeenByItsOwnerAndItsMembers_ChangedByItsOwnerAndItsEditors_AndOwnedByOne()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await CreateHouseholdAsync(token);
        await using var context = database.CreateContext();
        var pool = context.Pools.Where(pool => pool.Id == household.PoolId);

        (await pool.VisibleTo(household.OwnerId).AnyAsync(token)).Should().BeTrue();
        (await pool.VisibleTo(household.EditorId).AnyAsync(token)).Should().BeTrue();
        (await pool.VisibleTo(household.ViewerId).AnyAsync(token)).Should().BeTrue();
        (await pool.VisibleTo(household.StrangerId).AnyAsync(token)).Should().BeFalse();

        (await pool.EditableBy(household.OwnerId).AnyAsync(token)).Should().BeTrue();
        (await pool.EditableBy(household.EditorId).AnyAsync(token)).Should().BeTrue();
        (await pool.EditableBy(household.ViewerId).AnyAsync(token)).Should().BeFalse();
        (await pool.EditableBy(household.StrangerId).AnyAsync(token)).Should().BeFalse();

        (await pool.OwnedBy(household.OwnerId).AnyAsync(token)).Should().BeTrue();
        (await pool.OwnedBy(household.EditorId).AnyAsync(token)).Should().BeFalse();
    }

    [Theory]
    [InlineData(0, PoolRole.Owner, true)]
    [InlineData(1, PoolRole.Editor, true)]
    [InlineData(2, PoolRole.Viewer, false)]
    public async Task APoolLoadedForAUser_SaysWhatThatUserMayDo(int who, PoolRole role, bool canEdit)
    {
        var token = TestContext.Current.CancellationToken;
        var household = await CreateHouseholdAsync(token);
        var userId = new[] { household.OwnerId, household.EditorId, household.ViewerId }[who];
        await using var context = database.CreateContext();

        var pool = await context.Pools.AsNoTracking().VisibleTo(userId).WithMembershipOf(userId).SingleAsync(pool => pool.Id == household.PoolId, token);
        var handed = Summaries.Of(pool, userId);
        var forTheStranger = await context.Pools.AsNoTracking().WithMembershipOf(household.StrangerId).SingleAsync(pool => pool.Id == household.PoolId, token);

        // Of a pool in memory the rule of VisibleTo is asked without the database, and says the same.
        PoolAccess.Sees(pool, userId).Should().BeTrue();
        PoolAccess.Sees(forTheStranger, household.StrangerId).Should().BeFalse();

        Summaries.RoleIn(pool, userId).Should().Be(role);
        (handed.Role, handed.CanEdit, handed.IsOwner).Should().Be((role, canEdit, role == PoolRole.Owner));
        pool.Members.Should().OnlyContain(member => member.UserId == userId, "nobody else's membership is loaded");
    }

    [Fact]
    public async Task APlot_FollowsItsPool()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await CreateHouseholdAsync(token);
        await using var context = database.CreateContext();
        var plot = context.Plots.Where(plot => plot.Id == household.PlotId);

        (await plot.VisibleTo(household.ViewerId).AnyAsync(token)).Should().BeTrue();
        (await plot.VisibleTo(household.StrangerId).AnyAsync(token)).Should().BeFalse();
        (await plot.EditableBy(household.EditorId).AnyAsync(token)).Should().BeTrue();
        (await plot.EditableBy(household.ViewerId).AnyAsync(token)).Should().BeFalse();
    }

    [Fact]
    public async Task ACommitmentWithAShareInAnotherPool_IsSeenThere_WithThatShareOnly_AndChangedOnlyInItsOwn()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await CreateHouseholdAsync(token);
        await using var context = database.CreateContext();
        var line = context.PlannedLines.AsNoTracking().Where(line => line.Id == household.LineId);

        (await line.VisibleTo(household.StrangerId).AnyAsync(token)).Should().BeTrue("a part in a plot of the stranger's shows the line there");
        (await line.VisibleTo(household.OwnerId).AnyAsync(token)).Should().BeTrue();

        // What a page is handed of the line is said by Summaries: its pool where the user has access to it,
        // and the parts in the plots the user sees.
        var stored = await line.Include(line => line.Shares).SingleAsync(token);
        List<int> plotIds = [.. stored.Shares.Select(share => share.PlotId)];
        var poolOfOwner = await Summaries.SeenPoolsAsync(context, household.OwnerId, [stored.PoolId], token);
        var poolOfStranger = await Summaries.SeenPoolsAsync(context, household.StrangerId, [stored.PoolId], token);
        var forOwner = Summaries.Of(stored, poolOfOwner.GetValueOrDefault(stored.PoolId), await Summaries.SeenPlotsAsync(context, household.OwnerId, plotIds, token));
        var forStranger = Summaries.Of(stored, poolOfStranger.GetValueOrDefault(stored.PoolId), await Summaries.SeenPlotsAsync(context, household.StrangerId, plotIds, token));

        stored.Shares.Should().HaveCount(2);
        forOwner.Pool.Should().NotBeNull();
        forOwner.Parts.Should().ContainSingle().Which.PlotId.Should().Be(household.PlotId);
        forOwner.HasPartElsewhere.Should().BeTrue();
        forStranger.Pool.Should().BeNull();
        forStranger.Parts.Should().ContainSingle().Which.PlotId.Should().Be(household.StrangersPlotId);
        forStranger.Amount.Amount.Should().Be(forStranger.Parts[0].Amount, "of a pool that is not theirs a user is handed what goes out of their own plots, and not the whole");

        (await line.EditableBy(household.StrangerId).AnyAsync(token)).Should().BeFalse();
        (await line.EditableBy(household.EditorId).AnyAsync(token)).Should().BeTrue();
        (await line.EditableBy(household.ViewerId).AnyAsync(token)).Should().BeFalse();
    }

    [Fact]
    public async Task ARule_IsSeenWhereItTakesAndWhereItGives_AndChangedWhereItTakes()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await CreateHouseholdAsync(token);
        var (outsiderServices, outsider) = await database.CreateServicesForNewUserAsync(token);
        await outsiderServices.DisposeAsync();
        await using var context = database.CreateContext();
        var rule = context.AllotmentRules.Where(rule => rule.Id == household.RuleId);

        (await rule.VisibleTo(household.ViewerId).AnyAsync(token)).Should().BeTrue();
        (await rule.VisibleTo(household.StrangerId).AnyAsync(token)).Should().BeTrue("it gives to a plot of the stranger's pool");
        (await rule.VisibleTo(outsider.Id).AnyAsync(token)).Should().BeFalse();

        (await rule.EditableBy(household.EditorId).AnyAsync(token)).Should().BeTrue();
        (await rule.EditableBy(household.ViewerId).AnyAsync(token)).Should().BeFalse();
        (await rule.EditableBy(household.StrangerId).AnyAsync(token)).Should().BeFalse();
    }

    [Fact]
    public async Task AnAccount_FollowsItsPool()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await CreateHouseholdAsync(token);
        await using var context = database.CreateContext();
        var account = context.BankAccounts.Where(account => account.Id == household.BankAccountId);

        (await account.VisibleTo(household.ViewerId).AnyAsync(token)).Should().BeTrue();
        (await account.VisibleTo(household.StrangerId).AnyAsync(token)).Should().BeFalse();
        (await account.EditableBy(household.OwnerId).AnyAsync(token)).Should().BeTrue();
        (await account.EditableBy(household.EditorId).AnyAsync(token)).Should().BeTrue();
        (await account.EditableBy(household.ViewerId).AnyAsync(token)).Should().BeFalse();
    }

    [Fact]
    public async Task ARecordWithAShareInAnotherPool_IsNotSeenThere_AndItsPartsAreThoseOfPlotsTheUserSees()
    {
        var token = TestContext.Current.CancellationToken;
        var household = await CreateHouseholdAsync(token);
        await using var context = database.CreateContext();
        var record = context.Records.AsNoTracking().Where(record => record.Id == household.RecordId);

        (await record.VisibleTo(household.ViewerId).AnyAsync(token)).Should().BeTrue();
        (await record.VisibleTo(household.StrangerId).AnyAsync(token)).Should().BeFalse("a share in a plot of the stranger's does not show the account's record");
        (await record.EditableBy(household.EditorId).AnyAsync(token)).Should().BeTrue();
        (await record.EditableBy(household.ViewerId).AnyAsync(token)).Should().BeFalse();
        (await record.EditableBy(household.StrangerId).AnyAsync(token)).Should().BeFalse();

        // What a page is handed of the parts is said by Summaries: the plots the user sees, by their names,
        // and each part's amount as it is among all of them.
        var stored = await record.SelectMany(record => record.Shares).Select(share => new { share.PlotId, share.Parts }).ToListAsync(token);
        List<(int PlotId, decimal Parts)> shares = [.. stored.Select(share => (share.PlotId, share.Parts))];
        List<int> plotIds = [.. shares.Select(share => share.PlotId)];
        var seenByOwner = await Summaries.SeenPlotsAsync(context, household.OwnerId, plotIds, token);
        var seenByStranger = await Summaries.SeenPlotsAsync(context, household.StrangerId, plotIds, token);

        shares.Should().HaveCount(2);
        seenByOwner.Keys.Should().Equal(household.PlotId);
        Summaries.PartsOf(-90m, "GBP", shares, seenByOwner).Select(part => (part.PlotId, part.Parts, part.Amount)).Should().Equal((household.PlotId, 2m, -60m));
        Summaries.PartsOf(-90m, "GBP", shares, seenByStranger).Select(part => (part.Plot.Name, part.Plot.PoolName, part.Amount)).Should().Equal(("Personal", "The stranger's", -30m));
    }

    private async Task<Household> CreateHouseholdAsync(CancellationToken token)
    {
        var owner = await CreateUserAsync(token);
        var editor = await CreateUserAsync(token);
        var viewer = await CreateUserAsync(token);
        var stranger = await CreateUserAsync(token);

        var plot = new Plot { Name = "Bills", StartsOn = _january, CreatedAt = _now };
        var pool = new Pool { OwnerId = owner, Name = "The flat", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        pool.Plots.Add(plot);
        pool.Members.Add(new PoolMember { UserId = editor, Role = PoolRole.Editor, AddedAt = _now });
        pool.Members.Add(new PoolMember { UserId = viewer, Role = PoolRole.Viewer, AddedAt = _now });

        var strangersPlot = new Plot { Name = "Personal", StartsOn = _january, CreatedAt = _now };
        var strangersPool = new Pool { OwnerId = stranger, Name = "The stranger's", Currency = "GBP", StartsOn = _january, CreatedAt = _now };
        strangersPool.Plots.Add(strangersPlot);

        var line = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = "Energy", Amount = 90m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 12), IntervalMonths = 1, CreatedAt = _now };
        line.Shares.Add(new PlannedLineShare { Plot = plot, Parts = 2 });
        line.Shares.Add(new PlannedLineShare { Plot = strangersPlot, Parts = 1 });
        pool.Lines.Add(line);

        var rule = new AllotmentRule { Plot = strangersPlot, Kind = AllotmentRuleKind.Fixed, Amount = 30m, Currency = "GBP", FromMonth = _january };
        pool.Rules.Add(rule);

        var record = new Record { Date = new DateOnly(2027, 1, 13), Description = "ENERGY CO", Amount = -90m, Explanation = RecordExplanation.Plots, CreatedAt = _now };
        record.Shares.Add(new RecordShare { Plot = plot, Parts = 2 });
        record.Shares.Add(new RecordShare { Plot = strangersPlot, Parts = 1 });

        var account = new BankAccount { Name = "Current", Currency = "GBP", CreatedAt = _now };
        account.Records.Add(record);
        pool.BankAccounts.Add(account);

        await using var context = database.CreateContext();

        context.AddRange(pool, strangersPool);
        await context.SaveChangesAsync(token);

        return new Household(owner, editor, viewer, stranger, pool.Id, plot.Id, strangersPlot.Id, line.Id, rule.Id, account.Id, record.Id);
    }

    private async Task<int> CreateUserAsync(CancellationToken token)
    {
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await services.DisposeAsync();

        return user.Id;
    }

    private sealed record Household(int OwnerId, int EditorId, int ViewerId, int StrangerId, int PoolId, int PlotId, int StrangersPlotId, int LineId, int RuleId, int BankAccountId, int RecordId);
}