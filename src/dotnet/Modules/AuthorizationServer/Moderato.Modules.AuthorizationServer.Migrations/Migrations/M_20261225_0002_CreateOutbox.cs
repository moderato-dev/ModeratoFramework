using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.AuthorizationServer.Migrations.Migrations;

/// <summary>Version 3 of the authorization server: the outbox for the message about a new connection. Frozen. Public
/// only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0002, "authorization server: outbox")]
public sealed class M_20261225_0002_CreateOutbox : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql(OutboxTableScripts.CreateV1(AuthorizationServerMigrations.Schema));

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
