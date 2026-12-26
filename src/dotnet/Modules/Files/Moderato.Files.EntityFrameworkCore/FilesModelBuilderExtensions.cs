using Microsoft.EntityFrameworkCore;

namespace Moderato.Files.EntityFrameworkCore;

/// <summary>Maps the files table into a module's DbContext.</summary>
public static class FilesModelBuilderExtensions
{
    internal const int NameMaxLength = 255;

    internal const int ScannerMaxLength = 100;

    internal const int ThreatMaxLength = 200;

    /// <summary>Maps <see cref="FileTables.TableName"/> into the model's default schema. Call it in
    /// <c>OnModelCreating</c> of the module that keeps the records; the table comes from its migration
    /// (<c>FileTableScripts.CreateV1</c>).</summary>
    /// <param name="modelBuilder">The module's model builder.</param>
    public static ModelBuilder ApplyModeratoFiles(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<FileRow>(file =>
        {
            file.ToTable(FileTables.TableName);
            file.HasKey(f => f.Id).HasName($"PK_{FileTables.TableName}");
            file.Property(f => f.Id).ValueGeneratedNever();
            file.Property(f => f.Module).HasMaxLength(100);
            file.Property(f => f.Purpose).HasMaxLength(200);
            file.Property(f => f.Container).HasMaxLength(63).IsUnicode(false);
            file.Property(f => f.Folder).HasMaxLength(63).IsUnicode(false);
            file.Property(f => f.Path).HasMaxLength(200).IsUnicode(false);
            file.Property(f => f.Name).HasMaxLength(NameMaxLength);
            file.Property(f => f.ContentType).HasMaxLength(200);
            file.Property(f => f.Hash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
            file.Property(f => f.State).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            file.Property(f => f.UploadedBy).HasMaxLength(256);
            file.Property(f => f.OwnerType).HasMaxLength(200);
            file.Property(f => f.OwnerId).HasMaxLength(200);
            file.Property(f => f.ScannedWith).HasMaxLength(ScannerMaxLength);
            file.Property(f => f.SignatureVersion).HasMaxLength(ScannerMaxLength);
            file.Property(f => f.Threat).HasMaxLength(ThreatMaxLength);
            file.Property(f => f.Version).IsRowVersion();
            file.HasIndex(
                f => new { f.TenantId, f.Module, f.OwnerType, f.OwnerId },
                $"IX_{FileTables.TableName}_Owner");
            file.HasIndex(f => f.StartedAt, $"IX_{FileTables.TableName}_NotPickedUp")
                .HasFilter("[PickedUpAt] IS NULL");
            file.HasIndex(f => f.NextScanAt, $"IX_{FileTables.TableName}_NextScan")
                .HasFilter("[NextScanAt] IS NOT NULL");
        });
        return modelBuilder;
    }
}
