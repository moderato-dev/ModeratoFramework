namespace Moderato.StronglyTypedValues;

/// <summary>
/// All strongly typed values of one assembly, generated as <c>&lt;Module&gt;StronglyTypedValues.Catalog</c>. Layers walk it
/// with an <see cref="IStronglyTypedValueVisitor"/> to register OpenAPI schemas or EF Core value converters per type, without
/// reflection.
/// </summary>
public interface IStronglyTypedValueCatalog
{
    /// <summary>Calls the visitor once per strongly typed value, ordered by full type name.</summary>
    /// <param name="visitor">The visitor.</param>
    void Accept(IStronglyTypedValueVisitor visitor);
}
