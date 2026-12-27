using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Platform.Migrations.Migrations;

/// <summary>Version 1 of the platform module: its inbox and outbox, which carry its audit records. Frozen: a later
/// layout ships as a new migration. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0001, "platform: outbox")]
public sealed class M_20261225_0001_CreatePlatform : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql(OutboxTableScripts.CreateV1(PlatformMigrations.Schema));

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
