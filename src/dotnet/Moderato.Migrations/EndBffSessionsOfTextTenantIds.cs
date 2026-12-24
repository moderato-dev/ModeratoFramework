using FluentMigrator;

namespace Moderato.Migrations.Bff;

/// <summary>
/// Ends every session: a stored sign-in can hold a tenant id as text (ADR-0064) and cannot be read here. Users sign in
/// again. Public only because FluentMigrator finds exported migrations.
/// </summary>
[Migration(2026_12_23_0001, "bff: end sessions with text tenant ids")]
public sealed class EndBffSessionsOfTextTenantIds : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("DELETE FROM [bff].[Sessions];");

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
