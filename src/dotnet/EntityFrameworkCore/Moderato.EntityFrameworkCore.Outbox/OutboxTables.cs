namespace Moderato.EntityFrameworkCore.Outbox;

/// <summary>The names of a module's outbox and inbox tables, as the EF Core model
/// (<see cref="OutboxModelBuilderExtensions.ApplyModeratoOutbox"/>) maps them.
/// <c>ModuleMigrations.MigrateUp</c> creates them (<c>FrameworkTables.Outbox</c>); the schema-vs-model test checks both
/// agree.</summary>
public static class OutboxTables
{
    /// <summary>The outbox table.</summary>
    public const string OutboxTableName = "OutboxMessages";

    /// <summary>The inbox table.</summary>
    public const string InboxTableName = "InboxMessages";

    /// <summary>The HiLo sequence that numbers outbox messages in append order.</summary>
    public const string SequenceName = "OutboxMessageSequence";

    /// <summary>Values the sequence hands out per round trip (its increment).</summary>
    public const int SequenceBlockSize = 100;
}
