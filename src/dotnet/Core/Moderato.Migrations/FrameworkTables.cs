namespace Moderato.Migrations;

/// <summary>The framework tables a module uses; <c>ModuleMigrations.MigrateUp</c> creates and upgrades them in the
/// module's schema, with their own history <c>&lt;schema&gt;.ModeratoVersionInfo</c>.</summary>
[Flags]
public enum FrameworkTables
{
    /// <summary>The module maps none.</summary>
    None = 0,

    /// <summary>Outbox and inbox (<c>modelBuilder.ApplyModeratoOutbox()</c>).</summary>
    Outbox = 1,

    /// <summary>Idempotency records (<c>modelBuilder.ApplyModeratoIdempotency()</c>).</summary>
    Idempotency = 2,
}
