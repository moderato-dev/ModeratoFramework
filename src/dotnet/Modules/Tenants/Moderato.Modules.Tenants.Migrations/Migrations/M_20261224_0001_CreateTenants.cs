using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Tenants.Migrations.Migrations;

/// <summary>Version 1 of the tenant module: its inbox and outbox, the tenants and the slugs they hold. Frozen: a later
/// layout ships as a new migration. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0001, "tenants: tenants and slugs")]
public sealed class M_20261224_0001_CreateTenants : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql(OutboxTableScripts.CreateV1(TenantsMigrations.Schema));
        Execute.Sql("""
            CREATE TABLE [tenants].[Tenants] (
                [Id] uniqueidentifier NOT NULL,
                [Slug] varchar(63) NOT NULL,
                [Name] nvarchar(128) NOT NULL,
                [Status] varchar(16) NOT NULL,
                [Version] bigint NOT NULL,
                [CreatedAt] datetimeoffset NOT NULL,
                [CreatedBy] nvarchar(128) NULL,
                [ChangedAt] datetimeoffset NOT NULL,
                [ChangedBy] nvarchar(128) NULL,
                CONSTRAINT [PK_Tenants] PRIMARY KEY ([Id])
            );
            CREATE UNIQUE INDEX [UX_Tenants_Slug] ON [tenants].[Tenants] ([Slug]);

            CREATE TABLE [tenants].[TenantSlugs] (
                [Slug] varchar(63) NOT NULL,
                [TenantId] uniqueidentifier NOT NULL,
                [FreeFrom] datetimeoffset NULL,
                [CreatedAt] datetimeoffset NOT NULL,
                [CreatedBy] nvarchar(128) NULL,
                [ChangedAt] datetimeoffset NOT NULL,
                [ChangedBy] nvarchar(128) NULL,
                CONSTRAINT [PK_TenantSlugs] PRIMARY KEY ([Slug]),
                CONSTRAINT [FK_TenantSlugs_Tenants_TenantId] FOREIGN KEY ([TenantId])
                    REFERENCES [tenants].[Tenants] ([Id])
            );
            CREATE INDEX [IX_TenantSlugs_TenantId] ON [tenants].[TenantSlugs] ([TenantId]);
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
