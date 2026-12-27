using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.Settings.Infrastructure.Database.Configurations;

namespace Moderato.Modules.Settings.Infrastructure.Database;

// Not tenant-isolated: every instance loads the values of all tenants, and the scope column names the tenant.
internal sealed class SettingsDbContext(
    DbContextOptions<SettingsDbContext> options
) : DbContext(options)
{
    public DbSet<SettingValueRow> Values => Set<SettingValueRow>();

    public DbSet<SettingLimitRow> Limits => Set<SettingLimitRow>();

    public DbSet<SettingCorrectionRow> Corrections => Set<SettingCorrectionRow>();

    public DbSet<SettingsRevisionRow> Revisions => Set<SettingsRevisionRow>();

    public DbSet<SettingSecretRow> Secrets => Set<SettingSecretRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(SettingsTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyConfiguration(new SettingValueEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new SettingLimitEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new SettingCorrectionEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new SettingSecretEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new SettingsRevisionEntityTypeConfiguration());
    }
}
