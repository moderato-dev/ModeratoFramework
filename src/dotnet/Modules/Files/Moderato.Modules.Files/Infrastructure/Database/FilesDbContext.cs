using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Files.EntityFrameworkCore;

namespace Moderato.Modules.Files.Infrastructure.Database;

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
