using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues;

/// <summary>
/// EF Core generates values only for keys of integer or <see cref="Guid"/> CLR type, not for converted ones. This
/// convention marks a single-property primary key of an <c>int</c>/<c>long</c> ID as generated on add, so SQL Server
/// makes it an identity column. Guid and string IDs, and IDs with an <c>Owner</c>, stay assigned by the domain.
/// Explicit configuration (<c>ValueGeneratedNever()</c>) wins.
/// </summary>
internal sealed class IdentityKeyConvention(
    IReadOnlySet<Type> identityIds
) : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            if (entityType.FindPrimaryKey() is not { Properties: [var key] }
                || key.IsForeignKey()
                || !identityIds.Contains(key.ClrType))
            {
                continue;
            }

            key.Builder.ValueGenerated(ValueGenerated.OnAdd);
        }
    }
}
