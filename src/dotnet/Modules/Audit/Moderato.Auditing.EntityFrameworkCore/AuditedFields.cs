using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.Auditing.Primitives;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Auditing.EntityFrameworkCore;

// Property is null for the mark that a row was added or removed.
internal sealed record AuditedField(
    PropertyEntry? Property,
    string Field,
    bool IsValueExcluded,
    object? Original,
    AuditAction Action,
    OwnedRow? Row
);

// The fields of one aggregate that go in its record: its own, those of its owned values (OwnsOne: "buyerEmail") and
// those of its child rows (OwnsMany: "lines.quantity").
internal sealed class AuditedFields(
    AuditedEntity entity,
    string module,
    IAuditPolicy policy,
    OwnedEntries owned
)
{
    // Set by Moderato.EntityFrameworkCore.Concurrency (HasVersion) and Moderato.Units.EntityFrameworkCore (IsUnit),
    // which this package does not reference.
    private const string VersionPropertyAnnotation = "Moderato:VersionProperty";
    private const string NotAuditedAnnotation = "Moderato:NotAudited";

    private readonly List<AuditedField> _fields = [];

    public List<AuditedField> Collect(EntityEntry root, AuditAction action)
    {
        Collect(root, replaced: null, action, prefix: string.Empty, inherited: AuditFieldMode.Recorded, row: null);
        return _fields;
    }

    public static bool IsOwningTenant(IReadOnlyProperty property) =>
        property.IsShadowProperty() && property.ClrType == typeof(TenantId);

    private void Collect(
        EntityEntry entry,
        EntityEntry? replaced,
        AuditAction action,
        string prefix,
        AuditFieldMode inherited,
        OwnedRow? row)
    {
        foreach (var property in entry.Properties.Where(property => IsAudited(property.Metadata)))
            Add(property, replaced, action, FieldName(row, prefix + property.Metadata.Name), inherited, row);

        foreach (var navigation in OwnedEntries.NavigationsOf(entry))
        {
            var values = owned.Of(entry, navigation);
            if (!navigation.IsCollection)
            {
                foreach (var (value, old) in Pair(values))
                    Collect(value, old, ActionOf(value, old, action), prefix + navigation.Name, inherited, row);
                continue;
            }

            var field = FieldName(row, prefix + navigation.Name);
            var mode = ModeOf(field, inherited);
            if (mode == AuditFieldMode.Ignored)
                continue;

            foreach (var (value, old) in Pair(values))
                CollectRow(value, old, ActionOf(value, old, action), field, mode, row);
        }
    }

    private void CollectRow(
        EntityEntry entry,
        EntityEntry? replaced,
        AuditAction action,
        string field,
        AuditFieldMode mode,
        OwnedRow? parent)
    {
        var row = new OwnedRow(entry, action, parent, field, key => ModeOf($"{field}.{CamelCase(key)}", mode));
        if (action != AuditAction.Changed)
            _fields.Add(new AuditedField(null, field, IsValueExcluded: false, null, action, row));
        Collect(entry, replaced, action, prefix: string.Empty, mode, row);
    }

    private void Add(
        PropertyEntry property,
        EntityEntry? replaced,
        AuditAction action,
        string field,
        AuditFieldMode inherited,
        OwnedRow? row)
    {
        var mode = ModeOf(field, inherited);
        if (mode == AuditFieldMode.Ignored)
            return;

        var original = action == AuditAction.Created ? null
            : replaced is not null ? replaced.Property(property.Metadata.Name).OriginalValue
            : property.OriginalValue;
        if (action == AuditAction.Changed
            && ((replaced is null && !property.IsModified)
                || property.Metadata.GetValueComparer().Equals(original, property.CurrentValue)))
        {
            return;
        }

        _fields.Add(new AuditedField(property, field, mode == AuditFieldMode.ValueExcluded, original, action, row));
    }

    // A new instance in place of the loaded one (a record changed with "with", a row with the same key): EF Core
    // deletes the old one and adds the new one.
    private static IEnumerable<(EntityEntry Value, EntityEntry? Replaced)> Pair(IEnumerable<EntityEntry> values)
    {
        foreach (var sameKey in values.GroupBy(
            value => OwnedEntries.Key.Of(value, value.Metadata.FindPrimaryKey()!.Properties)))
        {
            var deleted = sameKey.FirstOrDefault(value => value.State == EntityState.Deleted);
            var present = sameKey.FirstOrDefault(value => value.State != EntityState.Deleted);
            yield return present is null ? (deleted!, null) : (present, deleted);
        }
    }

    private static AuditAction ActionOf(EntityEntry value, EntityEntry? replaced, AuditAction ofOwner)
    {
        if (ofOwner is AuditAction.Created or AuditAction.Deleted)
            return ofOwner;

        if (replaced is not null)
            return AuditAction.Changed;

        return value.State switch
        {
            EntityState.Added => AuditAction.Created,
            EntityState.Deleted => AuditAction.Deleted,
            _ => AuditAction.Changed,
        };
    }

    private string FieldName(OwnedRow? row, string name) =>
        row is null ? entity.FieldName(name) : $"{row.Field}.{CamelCase(name)}";

    private static string CamelCase(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);

    // A child row follows its collection: what holds for "lines" holds for "lines.price".
    private AuditFieldMode ModeOf(string field, AuditFieldMode inherited)
    {
        var own = policy.GetFieldMode(module, entity.EntityType, field);
        return own > inherited ? own : inherited;
    }

    // Technical columns are never field changes: keys (the entity or row ID), the link to the owner, the row's
    // version, values the database computes, the discriminator, the audit columns, the owning tenant, bookkeeping of
    // the framework. A business value that is also a concurrency token (the slug of a unit) is a field.
    private static bool IsAudited(IProperty property) =>
        !property.IsPrimaryKey()
        && !IsOwnerLink(property)
        && !IsVersion(property)
        && property.FindAnnotation(NotAuditedAnnotation) is null
        && property.ValueGenerated != ValueGenerated.OnAddOrUpdate
        && property != property.DeclaringType.ContainingEntityType.FindDiscriminatorProperty()
        && !(property.IsShadowProperty() && AuditColumns.IsAuditColumn(property.Name))
        && !IsOwningTenant(property);

    private static bool IsVersion(IProperty property) =>
        property.IsConcurrencyToken
        && property.DeclaringType.ContainingEntityType.FindAnnotation(VersionPropertyAnnotation)?.Value as string
            == property.Name;

    private static bool IsOwnerLink(IProperty property) =>
        property.DeclaringType.ContainingEntityType.FindOwnership()?.Properties.Contains(property) == true;
}
