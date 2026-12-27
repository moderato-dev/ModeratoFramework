using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>Version 3 of the identity module: the outbox of the app user events. Frozen. Public only because
/// FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0003, "identity: app user events")]
public sealed class M_20261224_0003_AddAppUserEvents : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql(OutboxTableScripts.CreateV1(IdentityMigrations.Schema));

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
