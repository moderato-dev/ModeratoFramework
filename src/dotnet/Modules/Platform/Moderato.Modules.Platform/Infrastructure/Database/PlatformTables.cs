namespace Moderato.Modules.Platform.Infrastructure.Database;

/// <summary>The platform module's tables in schema <c>platform</c> (only its outbox, for the audit records); the app's
/// Migrator creates them (<c>Moderato.Modules.Platform.Migrations</c>).</summary>
public static class PlatformTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "platform";
}
