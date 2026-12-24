using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Identity.Migrations;

/// <summary>Adds the module's outbox and inbox (<see cref="OutboxTableScripts.CreateV1"/>): security events travel to
/// the audit module through it. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0001, "identity: outbox for the security events")]
public sealed class AddIdentityOutbox : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql(OutboxTableScripts.CreateV1(IdentityMigrations.Schema));

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
