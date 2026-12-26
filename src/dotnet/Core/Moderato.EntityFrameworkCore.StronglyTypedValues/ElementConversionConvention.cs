using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues;

// Properties<T>().HaveConversion does not reach the elements of a primitive collection (List<OrderId>).
internal sealed class ElementConversionConvention(
    IReadOnlyDictionary<Type, Func<ValueConverter>> converters
) : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            foreach (var property in entityType.GetDeclaredProperties())
            {
                if (property.GetElementType() is not { } elementType
                    || !converters.TryGetValue(elementType.ClrType, out var createConverter))
                {
                    continue;
                }

                // An instance, not the converter type: EF Core 11 does not build the element mapping from a type set by
                // a convention. Convention source: an explicit ElementType(e => e.HasConversion(...)) wins.
                elementType.Builder.HasConversion(createConverter());
            }
        }
    }
}
