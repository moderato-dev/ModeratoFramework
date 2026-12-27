using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Moderato.Auditing.EntityFrameworkCore;

// The tracked owned values and rows of one save by owner; a navigation no longer shows the deleted ones.
internal sealed class OwnedEntries
{
    private readonly Dictionary<IEntityType, ILookup<Key, EntityEntry>> _entries;

    public OwnedEntries(IEnumerable<EntityEntry> tracked)
    {
        _entries = tracked
            .Where(entry => entry.Metadata.IsOwned())
            .GroupBy(entry => entry.Metadata)
            .ToDictionary(
                group => group.Key,
                group => group.ToLookup(entry => Key.Of(entry, group.Key.FindOwnership()!.Properties)));
    }

    public static IEnumerable<INavigation> NavigationsOf(EntityEntry owner) =>
        owner.Metadata.GetNavigations().Where(
            navigation => !navigation.IsOnDependent
                && navigation.TargetEntityType.IsOwned()
                && navigation.ForeignKey.IsOwnership);

    public IEnumerable<EntityEntry> Of(EntityEntry owner, INavigation navigation) =>
        _entries.TryGetValue(navigation.TargetEntityType, out var byOwner)
            ? byOwner[Key.Of(owner, navigation.ForeignKey.PrincipalKey.Properties)]
            : [];

    public bool HasChanges(EntityEntry owner) =>
        NavigationsOf(owner)
            .SelectMany(navigation => Of(owner, navigation))
            .Any(entry => entry.State != EntityState.Unchanged || HasChanges(entry));

    internal sealed record Key(string Values)
    {
        public static Key Of(EntityEntry entry, IReadOnlyList<IProperty> properties) =>
            new(string.Join('\u001f', properties.Select(property => ValueOf(entry, property))));

        // A row taken out of its owner can have lost the current value of its foreign key.
        private static object? ValueOf(EntityEntry entry, IProperty property)
        {
            var value = entry.Property(property.Name);
            return entry.State == EntityState.Deleted ? value.OriginalValue : value.CurrentValue;
        }
    }
}
