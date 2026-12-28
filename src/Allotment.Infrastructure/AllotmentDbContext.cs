using Allotment.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Allotment.Infrastructure;

/// <summary>
/// Allotment's database. The schema is the hand-written scripts under <c>sql/</c>; this class only maps it.
/// </summary>
public class AllotmentDbContext(DbContextOptions<AllotmentDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>
    /// The comparison a search of text is made with, which ignores case and accents, so "vodarenska" finds
    /// "Vodárenská". The name is SQL Server's: another database gives its own here.
    /// </summary>
    public const string SearchCollation = "Latin1_General_100_CI_AI";

    // An ISO 4217 code.
    private const string CurrencyColumn = "char(3)";

    public DbSet<User> Users => Set<User>();

    public DbSet<UserLogin> UserLogins => Set<UserLogin>();

    public DbSet<Pool> Pools => Set<Pool>();

    public DbSet<PoolMember> PoolMembers => Set<PoolMember>();

    public DbSet<PoolInvitation> PoolInvitations => Set<PoolInvitation>();

    public DbSet<Plot> Plots => Set<Plot>();

    public DbSet<PlannedLine> PlannedLines => Set<PlannedLine>();

    public DbSet<PlannedLineShare> PlannedLineShares => Set<PlannedLineShare>();

    public DbSet<AllotmentRule> AllotmentRules => Set<AllotmentRule>();

    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();

    public DbSet<StatementImport> StatementImports => Set<StatementImport>();

    public DbSet<Record> Records => Set<Record>();

    public DbSet<RecordShare> RecordShares => Set<RecordShare>();

    public DbSet<RecordRule> RecordRules => Set<RecordRule>();

    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

    public DbSet<PlanningRate> PlanningRates => Set<PlanningRate>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>
    /// A bank account read so that its row stays locked until the transaction ends, which the caller must
    /// have begun. Whoever reads it this way waits for everybody else who did, and no plain read waits: it is
    /// SQL Server's update lock. An account that is gone gives nothing. Whatever stores in an account or
    /// changes what its records are takes it: a statement's reading, a record added, changed or deleted, an
    /// import taken back, and the account's own change and deletion. Each takes the account's row before its
    /// records, so none decides on rows another is changing and no two wait for each other (D55).
    /// </summary>
    public IQueryable<BankAccount> LockedBankAccount(int accountId) =>
        BankAccounts.FromSql($"SELECT * FROM dbo.BankAccounts WITH (UPDLOCK, ROWLOCK) WHERE Id = {accountId}");

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // A time is UTC, to the millisecond, wherever it is stored: datetime2(3).
        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcDateTimeConverter>()
            .HavePrecision(3);

        // A month is the date of its first day, and an amount of money has four decimals wherever it is stored.
        configurationBuilder.Properties<Month>().HaveConversion<MonthConverter>();
        configurationBuilder.Properties<decimal>().HavePrecision(19, 4);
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

        modelBuilder.Entity<Pool>(pool =>
        {
            pool.Property(p => p.Name).HasMaxLength(Pool.NameMaxLength);
            pool.Property(p => p.Currency).HasColumnType(CurrencyColumn);
            pool.Property(p => p.Colour).HasConversion<string>().HasMaxLength(20);
            MapVersion(pool.Property(p => p.Version));

            // A pool does not go with its owner: the database allows one cascading path to PoolMembers, and that
            // is the member's own, so the code deletes a user's pools before the user.
            pool.HasOne(p => p.Owner).WithMany(u => u.Pools).HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<PoolMember>(member =>
        {
            member.HasKey(m => new { m.PoolId, m.UserId });
            member.Property(m => m.Role).HasConversion<string>().HasMaxLength(20);
            member.HasOne(m => m.Pool).WithMany(p => p.Members).HasForeignKey(m => m.PoolId).OnDelete(DeleteBehavior.Cascade);
            member.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PoolInvitation>(invitation =>
        {
            invitation.Property(i => i.TokenHash).HasColumnType("binary(32)");
            invitation.Property(i => i.Role).HasConversion<string>().HasMaxLength(20);
            invitation.HasOne(i => i.Pool).WithMany().HasForeignKey(i => i.PoolId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Plot>(plot =>
        {
            plot.Property(p => p.Name).HasMaxLength(Plot.NameMaxLength);
            plot.Property(p => p.Colour).HasConversion<string>().HasMaxLength(20);
            MapVersion(plot.Property(p => p.Version));
            plot.HasOne(p => p.Pool).WithMany(p => p.Plots).HasForeignKey(p => p.PoolId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlannedLine>(line =>
        {
            line.Property(l => l.Kind).HasConversion<string>().HasMaxLength(20);
            line.Property(l => l.Name).HasMaxLength(PlannedLine.NameMaxLength);
            line.Property(l => l.Currency).HasColumnType(CurrencyColumn);
            MapVersion(line.Property(l => l.Version));
            line.HasOne(l => l.Pool).WithMany(p => p.Lines).HasForeignKey(l => l.PoolId).OnDelete(DeleteBehavior.Cascade);
        });

        // A share and a rule go with the line or the pool they belong to, and not with their plot: the database
        // allows one cascading path from a pool, so the code deletes them before the plot.
        modelBuilder.Entity<PlannedLineShare>(share =>
        {
            share.HasKey(s => new { s.PlannedLineId, s.PlotId });
            share.Property(s => s.Parts).HasPrecision(9, 4);
            share.HasOne(s => s.Line).WithMany(l => l.Shares).HasForeignKey(s => s.PlannedLineId).OnDelete(DeleteBehavior.Cascade);
            share.HasOne(s => s.Plot).WithMany(p => p.Shares).HasForeignKey(s => s.PlotId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<AllotmentRule>(rule =>
        {
            rule.Property(r => r.Kind).HasConversion<string>().HasMaxLength(20);
            rule.Property(r => r.Currency).HasColumnType(CurrencyColumn);
            rule.Property(r => r.Percentage).HasPrecision(7, 4);
            MapVersion(rule.Property(r => r.Version));
            rule.HasOne(r => r.Pool).WithMany(p => p.Rules).HasForeignKey(r => r.PoolId).OnDelete(DeleteBehavior.Cascade);
            rule.HasOne(r => r.Plot).WithMany(p => p.Rules).HasForeignKey(r => r.PlotId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<BankAccount>(account =>
        {
            account.Property(a => a.Name).HasMaxLength(BankAccount.NameMaxLength);
            account.Property(a => a.Currency).HasColumnType(CurrencyColumn);
            account.Property(a => a.NumberEnd).HasColumnType("char(4)");
            MapVersion(account.Property(a => a.Version));
            account.HasOne(a => a.Pool).WithMany(p => p.BankAccounts).HasForeignKey(a => a.PoolId).OnDelete(DeleteBehavior.Cascade);
        });

        // An import stays when the user who read it goes.
        modelBuilder.Entity<StatementImport>(import =>
        {
            import.Property(i => i.Reader).HasMaxLength(StatementImport.ReaderMaxLength);
            import.HasOne(i => i.BankAccount).WithMany(a => a.Imports).HasForeignKey(i => i.BankAccountId).OnDelete(DeleteBehavior.Cascade);
            import.HasOne(i => i.User).WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        // A record goes with its account, and not with its import or its planned line: the database allows one
        // cascading path from an account and from a pool, so the code sees to the other two.
        modelBuilder.Entity<Record>(record =>
        {
            record.Property(r => r.Description).HasMaxLength(Record.DescriptionMaxLength);
            record.Property(r => r.BankType).HasMaxLength(Record.BankTypeMaxLength);
            record.Property(r => r.Note).HasMaxLength(Record.NoteMaxLength);
            record.Property(r => r.RowKey).HasColumnType("char(64)");
            record.Property(r => r.Explanation).HasConversion<string>().HasMaxLength(20);
            MapVersion(record.Property(r => r.Version));
            record.HasOne(r => r.BankAccount).WithMany(a => a.Records).HasForeignKey(r => r.BankAccountId).OnDelete(DeleteBehavior.Cascade);
            record.HasOne(r => r.Import).WithMany(i => i.Records).HasForeignKey(r => r.ImportId).OnDelete(DeleteBehavior.NoAction);
            record.HasOne(r => r.Line).WithMany().HasForeignKey(r => r.PlannedLineId).OnDelete(DeleteBehavior.NoAction);
        });

        // As a planned line's share: with its record, and deleted by the code before its plot.
        modelBuilder.Entity<RecordShare>(share =>
        {
            share.HasKey(s => new { s.RecordId, s.PlotId });
            share.Property(s => s.Parts).HasPrecision(9, 4);
            share.HasOne(s => s.Record).WithMany(r => r.Shares).HasForeignKey(s => s.RecordId).OnDelete(DeleteBehavior.Cascade);
            share.HasOne(s => s.Plot).WithMany().HasForeignKey(s => s.PlotId).OnDelete(DeleteBehavior.NoAction);
        });

        // A record rule goes with its pool, and not with the line or the plot it leads to: the code deletes it
        // before either.
        modelBuilder.Entity<RecordRule>(rule =>
        {
            rule.Property(r => r.Contains).HasMaxLength(RecordRule.ContainsMaxLength);
            rule.Property(r => r.Direction).HasConversion<string>().HasMaxLength(20);
            rule.Property(r => r.Explanation).HasConversion<string>().HasMaxLength(20);
            MapVersion(rule.Property(r => r.Version));
            rule.HasOne(r => r.Pool).WithMany(p => p.RecordRules).HasForeignKey(r => r.PoolId).OnDelete(DeleteBehavior.Cascade);
            rule.HasOne(r => r.Line).WithMany().HasForeignKey(r => r.PlannedLineId).OnDelete(DeleteBehavior.NoAction);
            rule.HasOne(r => r.Plot).WithMany().HasForeignKey(r => r.PlotId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ExchangeRate>(rate =>
        {
            rate.HasKey(r => new { r.Date, r.Currency });
            rate.Property(r => r.Currency).HasColumnType(CurrencyColumn);
            rate.Property(r => r.Rate).HasPrecision(18, 8);
        });

        modelBuilder.Entity<PlanningRate>(rate =>
        {
            rate.HasKey(r => new { r.UserId, r.Currency });
            rate.Property(r => r.Currency).HasColumnType(CurrencyColumn);
            rate.Property(r => r.Rate).HasPrecision(18, 8);
            rate.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    // A row's version is written by the database with every change of the row and read back after a save.
    // It is no concurrency token: only a save that depends on what it read names the version, in its own
    // WHERE, so that a change that does not, such as explaining a hundred records, is never refused because
    // one of them was noted meanwhile.
    private static void MapVersion(PropertyBuilder<byte[]> version) => version.HasColumnType("rowversion").ValueGeneratedOnAddOrUpdate();
}