using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;

namespace Moderato.EntityFrameworkCore.Auditing;

// One row of an owned child table (OwnsMany) in the record of its aggregate.
internal sealed class OwnedRow
{
    private readonly OwnedRow? _parent;
    private readonly IReadOnlyList<PropertyEntry> _keys;
    private readonly string? _id;
    private readonly bool _isIdRecorded;

    public OwnedRow(
        EntityEntry entry,
        AuditAction action,
        OwnedRow? parent,
        string field,
        Func<string, AuditFieldMode> modeOfKey)
    {
        _parent = parent;
        Action = action;
        Field = field;
        var ownership = entry.Metadata.FindOwnership()!.Properties;
        _keys = [
            .. entry.Metadata.FindPrimaryKey()!.Properties
                .Where(property => !ownership.Contains(property))
                .Select(property => entry.Property(property.Name))
        ];
        _isIdRecorded = _keys.All(key => modeOfKey(key.Metadata.Name) == AuditFieldMode.Recorded);
        HasTemporaryKey = action != AuditAction.Deleted && _keys.Any(key => key.IsTemporary);
        _id = HasTemporaryKey ? null : Format(entry.State == EntityState.Deleted);
    }

    public string Field { get; }

    public AuditAction Action { get; }

    public bool HasTemporaryKey { get; }

    // Read after the save for a key the database generated.
    public AuditChildRow ToAuditRow() => new(Id(), Action);

    private string? Id()
    {
        if (!_isIdRecorded)
            return null;

        var own = _id ?? Format(isDeleted: false);
        if (_parent is null)
            return own;

        return _parent.Id() is { } parent ? $"{parent}/{own}" : null;
    }

    private string Format(bool isDeleted) =>
        string.Join('/', _keys.Select(key => Text(key.Metadata, isDeleted ? key.OriginalValue : key.CurrentValue)));

    private static string Text(IProperty property, object? value) =>
        PendingAudit.ToAuditValue(property, value) is { } text ? AuditWireValue.From(text).Value : string.Empty;
}
