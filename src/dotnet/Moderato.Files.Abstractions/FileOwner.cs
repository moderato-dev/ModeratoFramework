using System.Globalization;

namespace Moderato.Files.Abstractions;

/// <summary>The entity a file belongs to; its module checks who may see the file.</summary>
/// <param name="EntityType">The entity type key, as in the audit policy (<c>event</c>).</param>
/// <param name="EntityId">The entity ID, as invariant text.</param>
public sealed record FileOwner(string EntityType, string EntityId)
{
    /// <summary>The owner of an ID of any type: <c>FileOwner.Of("event", id)</c>.</summary>
    /// <typeparam name="TId">The type of the ID.</typeparam>
    /// <param name="entityType">The entity type key.</param>
    /// <param name="id">The ID, written as invariant text.</param>
    public static FileOwner Of<TId>(string entityType, TId id)
        where TId : notnull =>
        new(entityType, id is IFormattable formattable
            ? formattable.ToString(null, CultureInfo.InvariantCulture)
            : id.ToString() ?? string.Empty);
}
