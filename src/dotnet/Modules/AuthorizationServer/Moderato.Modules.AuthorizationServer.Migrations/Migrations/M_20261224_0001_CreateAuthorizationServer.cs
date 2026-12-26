using FluentMigrator;

namespace Moderato.Modules.AuthorizationServer.Migrations.Migrations;

/// <summary>Version 1 of the authorization server: OpenIddict's tables as its EF Core stores map them (version 7),
/// with GUID keys. The schema comes with the history table. Frozen. Public only because FluentMigrator finds exported
/// migrations.</summary>
[Migration(2026_12_24_0001, "authorization server: OpenIddict's tables")]
public sealed class M_20261224_0001_CreateAuthorizationServer : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        CREATE TABLE [oauth].[OpenIddictApplications] (
            [Id] uniqueidentifier NOT NULL,
            [ApplicationType] nvarchar(50) NULL,
            [ClientId] nvarchar(100) NULL,
            [ClientSecret] nvarchar(max) NULL,
            [ClientType] nvarchar(50) NULL,
            [ConcurrencyToken] nvarchar(50) NULL,
            [ConsentType] nvarchar(50) NULL,
            [DisplayName] nvarchar(max) NULL,
            [DisplayNames] nvarchar(max) NULL,
            [JsonWebKeySet] nvarchar(max) NULL,
            [Permissions] nvarchar(max) NULL,
            [PostLogoutRedirectUris] nvarchar(max) NULL,
            [Properties] nvarchar(max) NULL,
            [RedirectUris] nvarchar(max) NULL,
            [Requirements] nvarchar(max) NULL,
            [Settings] nvarchar(max) NULL,
            CONSTRAINT [PK_OpenIddictApplications] PRIMARY KEY ([Id])
        );
        CREATE UNIQUE INDEX [IX_OpenIddictApplications_ClientId] ON [oauth].[OpenIddictApplications] ([ClientId]) WHERE [ClientId] IS NOT NULL;

        CREATE TABLE [oauth].[OpenIddictScopes] (
            [Id] uniqueidentifier NOT NULL,
            [ConcurrencyToken] nvarchar(50) NULL,
            [Description] nvarchar(max) NULL,
            [Descriptions] nvarchar(max) NULL,
            [DisplayName] nvarchar(max) NULL,
            [DisplayNames] nvarchar(max) NULL,
            [Name] nvarchar(200) NULL,
            [Properties] nvarchar(max) NULL,
            [Resources] nvarchar(max) NULL,
            CONSTRAINT [PK_OpenIddictScopes] PRIMARY KEY ([Id])
        );
        CREATE UNIQUE INDEX [IX_OpenIddictScopes_Name] ON [oauth].[OpenIddictScopes] ([Name]) WHERE [Name] IS NOT NULL;

        CREATE TABLE [oauth].[OpenIddictAuthorizations] (
            [Id] uniqueidentifier NOT NULL,
            [ApplicationId] uniqueidentifier NULL,
            [ConcurrencyToken] nvarchar(50) NULL,
            [CreationDate] datetime2 NULL,
            [Properties] nvarchar(max) NULL,
            [Scopes] nvarchar(max) NULL,
            [Status] nvarchar(50) NULL,
            [Subject] nvarchar(400) NULL,
            [Type] nvarchar(50) NULL,
            CONSTRAINT [PK_OpenIddictAuthorizations] PRIMARY KEY ([Id]),
            CONSTRAINT [FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [oauth].[OpenIddictApplications] ([Id])
        );
        CREATE INDEX [IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type] ON [oauth].[OpenIddictAuthorizations] ([ApplicationId], [Status], [Subject], [Type]);

        CREATE TABLE [oauth].[OpenIddictTokens] (
            [Id] uniqueidentifier NOT NULL,
            [ApplicationId] uniqueidentifier NULL,
            [AuthorizationId] uniqueidentifier NULL,
            [ConcurrencyToken] nvarchar(50) NULL,
            [CreationDate] datetime2 NULL,
            [ExpirationDate] datetime2 NULL,
            [Payload] nvarchar(max) NULL,
            [Properties] nvarchar(max) NULL,
            [RedemptionDate] datetime2 NULL,
            [ReferenceId] nvarchar(100) NULL,
            [Status] nvarchar(50) NULL,
            [Subject] nvarchar(400) NULL,
            [Type] nvarchar(150) NULL,
            CONSTRAINT [PK_OpenIddictTokens] PRIMARY KEY ([Id]),
            CONSTRAINT [FK_OpenIddictTokens_OpenIddictApplications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [oauth].[OpenIddictApplications] ([Id]),
            CONSTRAINT [FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId] FOREIGN KEY ([AuthorizationId]) REFERENCES [oauth].[OpenIddictAuthorizations] ([Id])
        );
        CREATE INDEX [IX_OpenIddictTokens_ApplicationId_Status_Subject_Type] ON [oauth].[OpenIddictTokens] ([ApplicationId], [Status], [Subject], [Type]);
        CREATE INDEX [IX_OpenIddictTokens_AuthorizationId] ON [oauth].[OpenIddictTokens] ([AuthorizationId]);
        CREATE UNIQUE INDEX [IX_OpenIddictTokens_ReferenceId] ON [oauth].[OpenIddictTokens] ([ReferenceId]) WHERE [ReferenceId] IS NOT NULL;
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
