using Allotment.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Allotment.Infrastructure;

/// <summary>
/// Allotment's database. The schema is the hand-written scripts under <c>sql/</c>; this class only maps it.
/// </summary>
public class AllotmentDbContext(DbContextOptions<AllotmentDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<User> Users => Set<User>();

    public DbSet<UserLogin> UserLogins => Set<UserLogin>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcDateTimeConverter>()
            .HavePrecision(3);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(200);
            user.Property(u => u.Email).HasMaxLength(320);
            user.Property(u => u.AvatarUrl).HasMaxLength(2000);

            // One JSON object in the Settings column; a colour and every other enum is stored by its name.
            user.ComplexProperty(u => u.Settings, settings =>
            {
                settings.ToJson();
                settings.Property(s => s.PrimaryColour).HasConversion<string>();
                settings.Property(s => s.Density).HasConversion<string>();
                settings.Property(s => s.Season).HasConversion<string>();
            });
        });

        modelBuilder.Entity<UserLogin>(login =>
        {
            login.HasKey(l => new { l.Provider, l.ProviderKey });
            login.Property(l => l.Provider).HasMaxLength(50);
            login.Property(l => l.ProviderKey).HasMaxLength(200);
            login.HasOne(l => l.User).WithMany(u => u.Logins).HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}