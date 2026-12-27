namespace Allotment.Tests.Services;

public class AccountServiceTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task DeletingTheAccount_TakesTheUserAndTheirLogins_AndLeavesOtherUsers()
    {
        var token = TestContext.Current.CancellationToken;
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;
        await friendServices.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Park, token);

        var isDeleted = await services.GetRequiredService<AccountService>().DeleteAccountAsync(token);

        isDeleted.Should().BeTrue();
        (await friendServices.GetRequiredService<UserService>().ExistsAsync(user.Id, token)).Should().BeFalse();
        (await friendServices.GetRequiredService<UserService>().ExistsAsync(friend.Id, token)).Should().BeTrue();
        (await friendServices.GetRequiredService<UserSettingsService>().GetAsync(token)).PrimaryColour.Should().Be(Colour.Park);

        await using var context = database.CreateContext();

        (await context.UserLogins.AnyAsync(login => login.UserId == user.Id, token)).Should().BeFalse();
        (await context.UserLogins.AnyAsync(login => login.UserId == friend.Id, token)).Should().BeTrue();
    }

    [Fact]
    public async Task DeletingTheAccount_TakesThePoolsAndWhatReachesIntoThem_AndLeavesTheRestOfOtherPeoplesPlans()
    {
        var token = TestContext.Current.CancellationToken;
        var now = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
        var january = new Month(2027, 1);
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;

        var usersPlot = new Plot { Name = "The user's bills", StartsOn = january, CreatedAt = now };
        var usersPool = new Pool { OwnerId = user.Id, Name = "The user's", Currency = "GBP", StartsOn = january, CreatedAt = now };
        usersPool.Plots.Add(usersPlot);

        var friendsPlot = new Plot { Name = "The friend's bills", StartsOn = january, CreatedAt = now };
        var friendsPool = new Pool { OwnerId = friend.Id, Name = "The friend's", Currency = "GBP", StartsOn = january, CreatedAt = now };
        friendsPool.Plots.Add(friendsPlot);
        friendsPool.Members.Add(new PoolMember { UserId = user.Id, Role = PoolRole.Editor, AddedAt = now });

        // The user's own plan reaches into the friend's plot, and the friend's into the user's.
        usersPool.Lines.Add(Commitment("The user's energy", usersPlot, friendsPlot));
        usersPool.Rules.Add(new AllotmentRule { Plot = friendsPlot, Kind = AllotmentRuleKind.Fixed, Amount = 20m, Currency = "GBP", FromMonth = january });
        friendsPool.Lines.Add(Commitment("Wholly the user's", usersPlot));
        friendsPool.Lines.Add(Commitment("Shared by both", usersPlot, friendsPlot));
        friendsPool.Rules.Add(new AllotmentRule { Plot = usersPlot, Kind = AllotmentRuleKind.Fixed, Amount = 30m, Currency = "GBP", FromMonth = january });
        friendsPool.Rules.Add(new AllotmentRule { Plot = friendsPlot, Kind = AllotmentRuleKind.Needs, FromMonth = january });

        await using (var context = database.CreateContext())
        {
            context.AddRange(usersPool, friendsPool);
            context.Add(new PlanningRate { UserId = user.Id, Currency = "EUR", Rate = 1.2m });
            await context.SaveChangesAsync(token);
        }

        var isDeleted = await services.GetRequiredService<AccountService>().DeleteAccountAsync(token);

        isDeleted.Should().BeTrue();

        await using (var context = database.CreateContext())
        {
            (await context.Pools.AnyAsync(pool => pool.Id == usersPool.Id, token)).Should().BeFalse();
            (await context.Plots.AnyAsync(plot => plot.Id == usersPlot.Id, token)).Should().BeFalse();
            (await context.PlanningRates.AnyAsync(rate => rate.UserId == user.Id, token)).Should().BeFalse();
            (await context.PoolMembers.AnyAsync(member => member.UserId == user.Id, token)).Should().BeFalse();

            var kept = await context.Pools.Include(pool => pool.Plots).Include(pool => pool.Lines).ThenInclude(line => line.Shares).Include(pool => pool.Rules).AsSplitQuery().SingleAsync(pool => pool.Id == friendsPool.Id, token);

            kept.Plots.Should().ContainSingle();
            kept.Lines.Should().ContainSingle("a commitment that has no share left goes with its last one").Which.Name.Should().Be("Shared by both");
            kept.Lines[0].Shares.Should().ContainSingle().Which.PlotId.Should().Be(friendsPlot.Id);
            kept.Rules.Should().ContainSingle().Which.Kind.Should().Be(AllotmentRuleKind.Needs);
            (await context.AllotmentRules.AnyAsync(rule => rule.PlotId == friendsPlot.Id && rule.PoolId != friendsPool.Id, token)).Should().BeFalse();
        }

        PlannedLine Commitment(string name, params Plot[] plots)
        {
            var line = new PlannedLine { Kind = PlannedLineKind.Commitment, Name = name, Amount = 90m, Currency = "GBP", StartsOn = new DateOnly(2027, 1, 12), IntervalMonths = 1, CreatedAt = now };
            line.Shares.AddRange(plots.Select(plot => new PlannedLineShare { Plot = plot }));

            return line;
        }
    }

    [Fact]
    public async Task DeletingAllData_TakesThePoolsTheUserOwns_AndKeepsTheAccountItsSettingsAndTheSharedPools()
    {
        var token = TestContext.Current.CancellationToken;
        var now = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
        var january = new Month(2027, 1);
        var (services, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = services;
        var (friendServices, friend) = await database.CreateServicesForNewUserAsync(token);
        await using var friendDisposal = friendServices;
        await services.GetRequiredService<UserSettingsService>().SetPrimaryColourAsync(Colour.Heather, token);

        var usersPool = new Pool { OwnerId = user.Id, Name = "The user's", Currency = "GBP", StartsOn = january, CreatedAt = now };
        usersPool.Plots.Add(new Plot { Name = "Bills", StartsOn = january, CreatedAt = now });
        usersPool.Members.Add(new PoolMember { UserId = friend.Id, Role = PoolRole.Viewer, AddedAt = now });

        var friendsPool = new Pool { OwnerId = friend.Id, Name = "The friend's", Currency = "GBP", StartsOn = january, CreatedAt = now };
        friendsPool.Members.Add(new PoolMember { UserId = user.Id, Role = PoolRole.Editor, AddedAt = now });

        await using (var context = database.CreateContext())
        {
            context.AddRange(usersPool, friendsPool);
            context.Add(new PlanningRate { UserId = user.Id, Currency = "EUR", Rate = 1.2m });
            await context.SaveChangesAsync(token);
        }

        var changes = 0;
        services.GetRequiredService<ChangeNotifier>().Changed += notice => changes += notice.Is(DataChange.Pools) ? 1 : 0;

        await services.GetRequiredService<AccountService>().DeleteDataAsync(token);

        changes.Should().Be(1);
        (await services.GetRequiredService<UserService>().ExistsAsync(user.Id, token)).Should().BeTrue();
        (await services.GetRequiredService<UserSettingsService>().GetAsync(token)).PrimaryColour.Should().Be(Colour.Heather);
        (await services.GetRequiredService<PoolService>().GetPoolsAsync(token)).Should().ContainSingle().Which.Id.Should().Be(friendsPool.Id);
        (await friendServices.GetRequiredService<PoolService>().GetPoolsAsync(token)).Should().ContainSingle().Which.Id.Should().Be(friendsPool.Id);

        await using (var context = database.CreateContext())
        {
            (await context.PlanningRates.AnyAsync(rate => rate.UserId == user.Id, token)).Should().BeFalse();
            (await context.UserLogins.AnyAsync(login => login.UserId == user.Id, token)).Should().BeTrue();
        }
    }

    [Fact]
    public async Task AReadOnlyUser_KeepsTheAccount()
    {
        var token = TestContext.Current.CancellationToken;
        var (ordinary, user) = await database.CreateServicesForNewUserAsync(token);
        await using var disposal = ordinary;
        await using var readOnly = database.CreateServicesFor(user, isReadOnly: true);

        var isDeleted = await readOnly.GetRequiredService<AccountService>().DeleteAccountAsync(token);

        isDeleted.Should().BeFalse();
        (await ordinary.GetRequiredService<UserService>().ExistsAsync(user.Id, token)).Should().BeTrue();
    }
}