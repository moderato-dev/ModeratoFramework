using FluentMigrator;

namespace Moderato.Migrations.Bff.Migrations;

/// <summary>
/// Version 1: the table of Microsoft's SQL Server distributed cache (what <c>dotnet sql-cache create</c> writes), as
/// <c>bff.Sessions</c>. Frozen: a later layout ships as a new migration. Public only because FluentMigrator finds
/// exported migrations.
/// </summary>
[Migration(2026_12_17_0001, "bff: sessions")]
public sealed class M_20261217_0001_CreateBffSessions : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        CREATE TABLE [bff].[Sessions] (
            [Id] nvarchar(449) COLLATE SQL_Latin1_General_CP1_CS_AS NOT NULL,
            [Value] varbinary(max) NOT NULL,
            [ExpiresAtTime] datetimeoffset NOT NULL,
            [SlidingExpirationInSeconds] bigint NULL,
            [AbsoluteExpiration] datetimeoffset NULL,
            CONSTRAINT [PK_Sessions] PRIMARY KEY CLUSTERED ([Id])
        );
        CREATE NONCLUSTERED INDEX [Index_ExpiresAtTime] ON [bff].[Sessions] ([ExpiresAtTime]);
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
