using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Settings;

namespace Moderato.Modules.Settings.Infrastructure;

// Not tenant-isolated: every instance loads the values of all tenants, and the scope column names the tenant.
internal sealed class SettingsDbContext(
    DbContextOptions<SettingsDbContext> options
) : DbContext(options)
{
    public DbSet<SettingValueRow> Values => Set<SettingValueRow>();

    public DbSet<SettingLimitRow> Limits => Set<SettingLimitRow>();

    public DbSet<SettingsRevisionRow> Revisions => Set<SettingsRevisionRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(SettingsTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<SettingValueRow>(value =>
        {
            value.ToTable(SettingsTables.ValuesTableName);
            value.HasKey(v => new { v.Layer, v.Scope, v.Key }).HasName($"PK_{SettingsTables.ValuesTableName}");
            value.Property(v => v.Layer).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            value.Property(v => v.Scope).HasMaxLength(128);
            value.Property(v => v.Key).HasMaxLength(SettingDefinition.KeyMaxLength);
            value.Property(v => v.Value).HasColumnType("nvarchar(max)");
        });
        modelBuilder.Entity<SettingLimitRow>(limit =>
        {
            limit.ToTable(SettingsTables.LimitsTableName);
            limit.HasKey(l => new { l.Layer, l.Scope, l.Key }).HasName($"PK_{SettingsTables.LimitsTableName}");
            limit.Property(l => l.Layer).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            limit.Property(l => l.Scope).HasMaxLength(128);
            limit.Property(l => l.Key).HasMaxLength(SettingDefinition.KeyMaxLength);
            limit.Property(l => l.Limit).HasColumnType("nvarchar(max)");
        });
        modelBuilder.Entity<SettingsRevisionRow>(revision =>
        {
            revision.ToTable(SettingsTables.RevisionTableName);
            revision.HasKey(r => r.Id).HasName($"PK_{SettingsTables.RevisionTableName}");
            revision.Property(r => r.Id).ValueGeneratedNever();
        });
    }
}
