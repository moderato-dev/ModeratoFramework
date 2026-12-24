using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Files;
using Moderato.EntityFrameworkCore.Outbox;

namespace Moderato.Modules.Files.Infrastructure;

internal sealed class FilesDbContext(
    DbContextOptions<FilesDbContext> options
) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(FilesModule.ModuleName);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoFiles();
    }
}
