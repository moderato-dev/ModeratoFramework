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

    public DbSet<SettingsRevisionRow> Revisions => Set<SettingsRevisionRow>();

    public DbSet<SettingSecretRow> Secrets => Set<SettingSecretRow>();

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
        modelBuilder.Entity<SettingSecretRow>(secret =>
        {
            secret.ToTable(SettingsTables.SecretsTableName);
            secret.HasKey(s => s.Name).HasName($"PK_{SettingsTables.SecretsTableName}");
            secret.Property(s => s.Name).HasMaxLength(ISecretStore.NameMaxLength)
                .UseCollation(SettingsTables.SecretNameCollation);
            secret.Property(s => s.ProtectedValue).HasColumnType("varchar(max)").IsUnicode(false);
        });
        modelBuilder.Entity<SettingsRevisionRow>(revision =>
        {
            revision.ToTable(SettingsTables.RevisionTableName);
            revision.HasKey(r => r.Id).HasName($"PK_{SettingsTables.RevisionTableName}");
            revision.Property(r => r.Id).ValueGeneratedNever();
        });
    }
}
