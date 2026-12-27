using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.Modules.Mail.Infrastructure.Database.Configurations;

internal sealed class FailedMailEntityTypeConfiguration : IEntityTypeConfiguration<FailedMailRow>
{
    public void Configure(EntityTypeBuilder<FailedMailRow> builder)
    {
        builder.ToTable(MailTables.FailedMailsTableName);
        builder.HasKey(f => f.Id).HasName($"PK_{MailTables.FailedMailsTableName}");
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.Template).HasMaxLength(190);
        builder.Property(f => f.Error).HasMaxLength(400);
        builder.Property(f => f.Payload).HasColumnType("nvarchar(max)");
        builder.HasIndex(f => f.FailedAt).HasDatabaseName($"IX_{MailTables.FailedMailsTableName}_FailedAt");
    }
}
