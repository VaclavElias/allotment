using System.Security.Claims;

namespace Allotment.Tests.Services;

public class AllotmentPrincipalTests
{
    [Fact]
    public void Create_CarriesAllotmentsUserId()
    {
        var user = new User { Id = 42, DisplayName = "Ada Lovelace", Email = "ada@example.com", AvatarUrl = "https://example.com/ada.png" };

        var principal = AllotmentPrincipal.Create(user);

        principal.Identity!.IsAuthenticated.Should().BeTrue();
        principal.GetUserId().Should().Be(42);
        principal.FindFirstValue(ClaimTypes.Name).Should().Be("Ada Lovelace");
        principal.FindFirstValue(ClaimTypes.Email).Should().Be("ada@example.com");
        principal.FindFirstValue(AllotmentPrincipal.AvatarClaimType).Should().Be("https://example.com/ada.png");
    }

    [Fact]
    public void Create_MarksOnlyTheUserItIsToldTo_AsReadOnly()
    {
        var user = new User { Id = 42, DisplayName = "Demo visitor", Email = "demo@allotment.invalid" };

        AllotmentPrincipal.Create(user).IsReadOnly().Should().BeFalse();
        AllotmentPrincipal.Create(user, isReadOnly: true).IsReadOnly().Should().BeTrue();
        AllotmentPrincipal.Create(user, isReadOnly: true).GetUserId().Should().Be(42);
    }

    [Fact]
    public void GetUserId_IsNullForAnAnonymousVisitor()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity());

        principal.GetUserId().Should().BeNull();
    }
}