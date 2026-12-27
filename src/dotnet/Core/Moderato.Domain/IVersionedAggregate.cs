namespace Moderato.Domain;

/// <summary>
/// Infrastructure-only view of an aggregate's stored version. <see cref="AggregateRoot"/> implements it explicitly,
/// so domain code cannot reach it through the aggregate type. Repositories call it after a successful save.
/// </summary>
public interface IVersionedAggregate
{
    /// <summary>The domain marked the aggregate as changed (<c>MarkChanged</c>) since it was loaded or last saved.
    /// </summary>
    bool IsMarkedChanged { get; }

    /// <summary>Sets the version the store assigned when the aggregate was saved, and clears the mark.</summary>
    /// <param name="version">The new stored version.</param>
    void AcceptStoredVersion(long version);
}
