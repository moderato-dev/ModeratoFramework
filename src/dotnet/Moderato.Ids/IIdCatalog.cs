namespace Moderato.Ids;

/// <summary>
/// All IDs of one assembly, generated as <c>&lt;Module&gt;Ids.Catalog</c>. Layers walk it with an <see cref="IIdVisitor"/>
/// to register JSON converters, OpenAPI schemas or EF Core value converters per ID, without reflection.
/// </summary>
public interface IIdCatalog
{
    /// <summary>Calls <see cref="IIdVisitor.Visit{TId, TValue}"/> once per ID, ordered by full type name.</summary>
    /// <param name="visitor">The visitor.</param>
    void Accept(IIdVisitor visitor);
}
