using System.Security.Claims;

namespace Allotment.Tests.Services;

/// <summary>
/// The services work for whoever their scope was told of, once, at its edge: a circuit, a request or a job (D56).
/// With nobody told they refuse, and one scope works for one user.
/// </summary>
public class CurrentUserTests(DatabaseFixture database) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task WithNobodySetAsTheCaller_TheServicesRefuseToWork()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = database.CreateServices();

        var read = () => services.GetRequiredService<PoolService>().GetPoolsAsync(token);
        var readMonths = () => services.GetRequiredService<ProjectionService>().GetOverviewAsync(token: token);
        var readRecords = () => services.GetRequiredService<RecordQueries>().GetUnexplainedCountAsync(1, token);
        var readSettings = () => services.GetRequiredService<UserSettingsService>().GetAsync(token);
        var change = () => services.GetRequiredService<PoolService>().RenameAsync(1, "Nobody's", token);
        var create = () => services.GetRequiredService<PoolService>().CreateAsync("Nobody's", "GBP", token);

        await read.Should().ThrowAsync<InvalidOperationException>().WithMessage("Nobody is signed in*");
        await readMonths.Should().ThrowAsync<InvalidOperationException>().WithMessage("Nobody is signed in*");
        await readRecords.Should().ThrowAsync<InvalidOperationException>().WithMessage("Nobody is signed in*");
        await readSettings.Should().ThrowAsync<InvalidOperationException>().WithMessage("Nobody is signed in*");
        await change.Should().ThrowAsync<InvalidOperationException>().WithMessage("Nobody is signed in*");
        await create.Should().ThrowAsync<InvalidOperationException>().WithMessage("Nobody is signed in*");
    }

    [Fact]
    public async Task AVisitorWhoIsNotSignedIn_IsNobody()
    {
        await using var services = database.CreateServices();
        var currentUser = services.GetRequiredService<CurrentUser>();

        currentUser.Set(new ClaimsPrincipal(new ClaimsIdentity()));

        var ask = () => currentUser.GetId();

        ask.Should().Throw<InvalidOperationException>().WithMessage("Nobody is signed in*");
        currentUser.IsReadOnly.Should().BeFalse();
    }

    // The reference rates are fetched by a job with no user: what works for nobody needs nobody told.
    [Fact]
    public async Task WhatWorksForNoUser_NeedsNobodyTold()
    {
        var token = TestContext.Current.CancellationToken;
        await using var services = database.CreateServices();

        var signIn = () => services.GetRequiredService<UserService>().SignInAsync(new ExternalLogin("test", Guid.NewGuid().ToString("N"), "Somebody", "somebody@example.com", null), token);
        var demo = () => services.GetRequiredService<DemoService>().GetUserAsync(token);

        await signIn.Should().NotThrowAsync();
        await demo.Should().NotThrowAsync();
    }

    // One provider, as the app has, and a scope for each caller, as a circuit or a request is.
    [Fact]
    public async Task TwoCallers_OneAfterTheOther_EachWorkWithTheirOwn()
    {
        var token = TestContext.Current.CancellationToken;
        var ann = await database.CreateUserAsync(token);
        var ben = await database.CreateUserAsync(token);
        await using var services = database.CreateServices();

        await using (var first = services.CreateAsyncScope())
        {
            first.ServiceProvider.GetRequiredService<CurrentUser>().Set(AllotmentPrincipal.Create(ann));

            await first.ServiceProvider.GetRequiredService<PoolService>().CreateAsync("Ann's", "GBP", token);
        }

        await using var second = services.CreateAsyncScope();
        second.ServiceProvider.GetRequiredService<CurrentUser>().Set(AllotmentPrincipal.Create(ben, isReadOnly: true));

        // The second caller finds nothing of the first, and is read only though the first was not.
        var create = () => second.ServiceProvider.GetRequiredService<PoolService>().CreateAsync("Ben's", "GBP", token);

        (await second.ServiceProvider.GetRequiredService<PoolService>().GetPoolsAsync(token)).Should().BeEmpty();
        await create.Should().ThrowAsync<InvalidOperationException>().WithMessage("*read only*");

        await using var third = services.CreateAsyncScope();
        third.ServiceProvider.GetRequiredService<CurrentUser>().Set(AllotmentPrincipal.Create(ann));

        (await third.ServiceProvider.GetRequiredService<PoolService>().GetPoolsAsync(token)).Should().ContainSingle().Which.Name.Should().Be("Ann's");

        // A scope that nobody told of a caller stays nobody's, whoever the others work for.
        await using var untold = services.CreateAsyncScope();
        var read = () => untold.ServiceProvider.GetRequiredService<PoolService>().GetPoolsAsync(token);

        await read.Should().ThrowAsync<InvalidOperationException>().WithMessage("Nobody is signed in*");
    }

    [Fact]
    public async Task ASecondCallerInOneScope_IsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var (annServices, ann) = await database.CreateServicesForNewUserAsync(token);
        var ben = await database.CreateUserAsync(token);
        await using var disposal = annServices;
        var currentUser = annServices.GetRequiredService<CurrentUser>();

        var another = () => currentUser.Set(AllotmentPrincipal.Create(ben));
        var sameReadOnly = () => currentUser.Set(AllotmentPrincipal.Create(ann, isReadOnly: true));
        var same = () => currentUser.Set(AllotmentPrincipal.Create(ann));
        var nobody = () => currentUser.Set(new ClaimsPrincipal(new ClaimsIdentity()));

        another.Should().Throw<InvalidOperationException>().WithMessage("*another user*");
        sameReadOnly.Should().Throw<InvalidOperationException>().WithMessage("*another user*");
        same.Should().NotThrow();
        nobody.Should().NotThrow();
        currentUser.GetId().Should().Be(ann.Id);
        currentUser.IsReadOnly.Should().BeFalse();
    }
}