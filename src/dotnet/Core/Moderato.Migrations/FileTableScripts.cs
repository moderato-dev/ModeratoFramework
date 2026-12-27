namespace Moderato.Migrations;

/// <summary>
/// The frozen DDL of a module's file records (<c>Moderato.Files.EntityFrameworkCore</c> maps the version 1 table), for
/// the migration of the module that keeps them: <c>Execute.Sql(FileTableScripts.CreateV1(BankingNames.Module))</c>.
/// </summary>
public static class FileTableScripts
{
    /// <summary>The version 1 table and its indexes in <paramref name="schema"/> (which must exist). Never changes: a
    /// later layout ships as a new version.</summary>
    /// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier (letters, digits,
    /// underscores).</exception>
    public static string CreateV1(string schema)
    {
        SchemaName.ThrowIfNotPlain(schema, nameof(schema));
        return $"""
            CREATE TABLE [{schema}].[Files] (
                [Id] uniqueidentifier NOT NULL,
                [TenantId] uniqueidentifier NULL,
                [Module] nvarchar(100) NOT NULL,
                [Purpose] nvarchar(200) NOT NULL,
                [Container] varchar(63) NOT NULL,
                [Folder] varchar(63) NOT NULL,
                [Path] varchar(200) NOT NULL,
                [Name] nvarchar(255) NOT NULL,
                [ContentType] nvarchar(200) NOT NULL,
                [Size] bigint NOT NULL,
                [Hash] char(64) NULL,
                [State] varchar(16) NOT NULL,
                [UploadedBy] nvarchar(256) NOT NULL,
                [StartedAt] datetimeoffset NOT NULL,
                [UploadExpiresAt] datetimeoffset NOT NULL,
                [OwnerType] nvarchar(200) NULL,
                [OwnerId] nvarchar(200) NULL,
                [PickedUpAt] datetimeoffset NULL,
                [MissingSince] datetimeoffset NULL,
                [ReceivedAt] datetimeoffset NULL,
                [ScanDeadline] datetimeoffset NULL,
                [NextScanAt] datetimeoffset NULL,
                [ScannedAt] datetimeoffset NULL,
                [ScannedWith] nvarchar(100) NULL,
                [SignatureVersion] nvarchar(100) NULL,
                [Threat] nvarchar(200) NULL,
                [QuarantinedAt] datetimeoffset NULL,
                [Version] rowversion NOT NULL,
                CONSTRAINT [PK_Files] PRIMARY KEY CLUSTERED ([Id])
            );
            CREATE INDEX [IX_Files_Owner] ON [{schema}].[Files] ([TenantId], [Module], [OwnerType], [OwnerId]);
            CREATE INDEX [IX_Files_NotPickedUp] ON [{schema}].[Files] ([StartedAt]) WHERE [PickedUpAt] IS NULL;
            CREATE INDEX [IX_Files_NextScan] ON [{schema}].[Files] ([NextScanAt]) WHERE [NextScanAt] IS NOT NULL;
            """;
    }
}
