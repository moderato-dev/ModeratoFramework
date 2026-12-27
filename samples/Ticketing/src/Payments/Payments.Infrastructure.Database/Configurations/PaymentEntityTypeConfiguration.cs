using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.Units.EntityFrameworkCore;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Infrastructure.Database.Configurations;

internal sealed class PaymentEntityTypeConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.IsSharedAcrossUnits();
        builder.Property(p => p.CustomerId).HasMaxLength(PaymentConstants.CustomerIdMaxLength);
        builder.Property(p => p.Currency).HasMaxLength(PaymentConstants.CurrencyLength).IsUnicode(false);
        builder.Property(p => p.State).HasConversion<string>().HasMaxLength(StringLengths.Code).IsUnicode(false);
        builder.Property(p => p.ProviderReference).HasMaxLength(
            PaymentConstants.ProviderReferenceMaxLength).IsUnicode(false);
        builder.Property(p => p.RedirectUrl).HasMaxLength(StringLengths.Url).IsUnicode(false);
        builder.Property(p => p.FailureReason).HasMaxLength(PaymentConstants.ReasonMaxLength);
        builder.Property(p => p.RefundReason).HasMaxLength(PaymentConstants.ReasonMaxLength);
        builder.Property(p => p.RefundReference).HasMaxLength(
            PaymentConstants.ProviderReferenceMaxLength).IsUnicode(
            false);
        // EF Core's JSON array of event IDs
        builder.PrimitiveCollection(p => p.ProviderEvents).HasColumnType("nvarchar(max)");
        builder.HasVersion();
        builder.IsTenantOwned();
        builder.HasAuditColumns();
    }
}
