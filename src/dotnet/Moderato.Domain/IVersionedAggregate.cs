namespace Moderato.Domain;

/// <summary>
/// Infrastructure-only view of an aggregate's stored version. <see cref="AggregateRoot"/> implements it explicitly,
/// so domain code cannot reach it through the aggregate type. Repositories call it after a successful save.
/// </summary>
public interface IVersionedAggregate
{
    /// <summary>Sets the version the store assigned when the aggregate was saved.</summary>
    /// <param name="version">The new stored version.</param>
    void AcceptStoredVersion(long version);
}
