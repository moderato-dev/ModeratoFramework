using Microsoft.EntityFrameworkCore;

namespace Moderato.EntityFrameworkCore.Idempotency;

/// <summary>Maps the idempotency table into a module's DbContext.</summary>
public static class IdempotencyModelBuilderExtensions
{
    /// <summary>
    /// Maps <see cref="IdempotencyTables.TableName"/> into the model's default schema (the module's:
    /// <c>modelBuilder.HasDefaultSchema("banking")</c>). Every column states its length, so a module's default string length
    /// (<c>StringLengths.Default</c>) never changes it. Call it in <c>OnModelCreating</c>; the table comes from the module's
    /// migration (<c>IdempotencyTableScripts.CreateV1</c> of <c>Moderato.Migrations</c>).
    /// </summary>
    /// <param name="modelBuilder">The module's model builder.</param>
    /// <returns>The same builder.</returns>
    public static ModelBuilder ApplyModeratoIdempotency(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<IdempotencyRecordRow>(record =>
        {
            record.ToTable(IdempotencyTables.TableName);
            record.HasKey(r => r.Id).HasName($"PK_{IdempotencyTables.TableName}");
            record.Property(r => r.Id).HasMaxLength(64).IsFixedLength().IsUnicode(false).ValueGeneratedNever();
            record.Property(r => r.TenantId).HasMaxLength(64);
            record.Property(r => r.UserId).HasMaxLength(256);
            record.Property(r => r.Endpoint).HasMaxLength(450);
            record.Property(r => r.IdempotencyKey).HasMaxLength(255);
            record.Property(r => r.RequestHash).HasMaxLength(64).IsUnicode(false);
            record.Property(r => r.ResponseHeaders).HasColumnType("nvarchar(max)");
            record.HasIndex(r => r.ExpiresAt, $"IX_{IdempotencyTables.TableName}_ExpiresAt");
        });
        return modelBuilder;
    }
}
