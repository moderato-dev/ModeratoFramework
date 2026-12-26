using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace Moderato.StronglyTypedValues.EntityFrameworkCore;

// EF Core generates values only for keys of integer or Guid CLR type, not for converted ones. IDs with an Owner stay
// assigned by the domain.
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
