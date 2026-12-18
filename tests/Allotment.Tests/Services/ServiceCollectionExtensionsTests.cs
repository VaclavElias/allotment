using Allotment.Infrastructure;

namespace Allotment.Tests.Services;

public class ServiceCollectionExtensionsTests
{
    private const string ConnectionString = @"Server=(localdb)\MSSQLLocalDB;Database=Allotment_NotOpened;Trusted_Connection=True";

    [Fact]
    public void AddAllotmentServices_RegistersTheContextFactory()
    {
        var services = new ServiceCollection();

        services.AddAllotmentServices(ConnectionString);

        using var provider = services.BuildServiceProvider();
        provider.GetService<IDbContextFactory<AllotmentDbContext>>().Should().NotBeNull();
    }

    [Fact]
    public void AddAllotmentServices_ThrowsOnNullServices()
    {
        IServiceCollection services = null!;

        var act = () => services.AddAllotmentServices(ConnectionString);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void AddAllotmentServices_ThrowsOnAnEmptyConnectionString(string connectionString)
    {
        var services = new ServiceCollection();

        var act = () => services.AddAllotmentServices(connectionString);

        act.Should().Throw<ArgumentException>();
    }
}