using Microsoft.EntityFrameworkCore;

namespace Moderato.EntityFrameworkCore.Outbox;

/// <summary>Maps the outbox and inbox tables into a module's DbContext.</summary>
public static class OutboxModelBuilderExtensions
{
    /// <summary>
    /// Maps <see cref="OutboxTables.OutboxTableName"/>, <see cref="OutboxTables.InboxTableName"/> and
    /// <see cref="OutboxTables.SequenceName"/> into the model's default schema (the module's:
    /// <c>modelBuilder.HasDefaultSchema("banking")</c>). Every column states its length, so a module's default string
    /// length (<c>StringLengths.Default</c>) never changes it. Call it in <c>OnModelCreating</c>; the tables come from
    /// the module's migration (<c>OutboxTableScripts.CreateV1</c> of <c>Moderato.Migrations</c>).
    /// </summary>
    /// <param name="modelBuilder">The module's model builder.</param>
    /// <returns>The same builder.</returns>
    public static ModelBuilder ApplyModeratoOutbox(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasSequence<long>(OutboxTables.SequenceName).StartsAt(1).IncrementsBy(
            OutboxTables.SequenceBlockSize);
        modelBuilder.Entity<OutboxMessageRow>(outbox =>
        {
            outbox.ToTable(OutboxTables.OutboxTableName);
            outbox.HasKey(r => r.Sequence).HasName($"PK_{OutboxTables.OutboxTableName}");
            outbox.Property(r => r.Sequence).UseHiLo(OutboxTables.SequenceName);
            outbox.Property(r => r.Type).HasMaxLength(200);
            outbox.Property(r => r.Source).HasMaxLength(100);
            outbox.Property(r => r.Headers).HasColumnType("nvarchar(max)");
            outbox.Property(r => r.PartitionKey).HasMaxLength(200);
            outbox.Property(r => r.LastError).HasMaxLength(EntityFrameworkOutboxStore.LastErrorMaxLength);
            outbox.HasIndex(r => r.MessageId, $"IX_{OutboxTables.OutboxTableName}_MessageId").IsUnique();
            outbox.HasIndex(r => new { r.OccurredAt, r.Sequence }, $"IX_{OutboxTables.OutboxTableName}_Pending")
                .HasFilter("[RetryAt] IS NOT NULL")
                .IncludeProperties(r => new { r.RetryAt, r.LeasedUntil });
        });
        modelBuilder.Entity<InboxMessageRow>(inbox =>
        {
            inbox.ToTable(OutboxTables.InboxTableName);
            inbox.HasKey(
                r => new { r.Subscription, r.MessageId }).HasName($"PK_{OutboxTables.InboxTableName}").IsClustered(
                    false);
            inbox.Property(r => r.Subscription).HasMaxLength(300);
            inbox.HasIndex(r => r.ProcessedAt, $"IX_{OutboxTables.InboxTableName}_ProcessedAt").IsClustered();
        });
        return modelBuilder;
    }
}
