using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.Auditing;

internal sealed class PendingAudit
{
    private readonly EntityEntry _entry;
    private readonly AuditedEntity _entity;
    private readonly string _module;
    private readonly AuditLevel _level;
    private readonly AuditAction _action;
    private readonly List<AuditedField> _fields;

    private PendingAudit(
        EntityEntry entry,
        AuditedEntity entity,
        string module,
        AuditLevel level,
        AuditAction action,
        List<AuditedField> fields)
    {
        _entry = entry;
        _entity = entity;
        _module = module;
        _level = level;
        _action = action;
        _fields = fields;
        IsWaitingForTheSave = (action != AuditAction.Deleted && entry.Properties.Any(p => p.IsTemporary))
            || fields.Any(field => field.Row?.HasTemporaryKey == true);
    }

    public bool IsWaitingForTheSave { get; }

    public static PendingAudit? Capture(
        EntityEntry entry,
        AuditedEntity entity,
        string module,
        AuditLevel level,
        IAuditPolicy policy,
        OwnedEntries owned)
    {
        var action = entry.State switch
        {
            EntityState.Added => AuditAction.Created,
            EntityState.Deleted => AuditAction.Deleted,
            _ => AuditAction.Changed,   // Modified, or Unchanged with a changed owned value or child row
        };
        var fields = new AuditedFields(entity, module, policy, owned).Collect(entry, action);
        return action == AuditAction.Changed && fields.Count == 0
            ? null
            : new PendingAudit(entry, entity, module, level, action, fields);
    }

    public AuditRecord ToRecord(AuditRecordHeader header, Guid recordId) => header.ToRecord(
        recordId,
        _module,
        _entity.EntityType,
        _entity.FormatId(_entry.Entity),
        _action) with
    {
        TenantId = RowTenant() ?? header.TenantId,
        // A handler that also writes while it answers a read: whoever may see reads does not see changes.
        Category = header.Category == AuditCategory.Read ? AuditCategory.Change : header.Category,
        Changes = _level >= AuditLevel.Full ? Changes() : [],
    };

    // Wins over the scope's tenant: host maintenance has none and the row names it. Null before the tenant write guard
    // has run.
    private Guid? RowTenant() =>
        _entry.Properties.FirstOrDefault(
            p => AuditedFields.IsOwningTenant(
                p.Metadata))?.CurrentValue is TenantId tenant && tenant != default ? tenant.Value : null;

    private List<AuditFieldChange> Changes()
    {
        var changes = new List<AuditFieldChange>();
        foreach (var row in _fields.GroupBy(field => field.Row))
        {
            var ofRow = row.Select(Change).OfType<AuditFieldChange>().ToList();
            // An added or removed row shows even when it has no field to record.
            if (ofRow.Count == 0 && row.Key is { Action: AuditAction.Created or AuditAction.Deleted } empty)
                ofRow.Add(new AuditFieldChange(empty.Field, null, null) { Row = empty.ToAuditRow() });
            changes.AddRange(ofRow);
        }

        return changes;
    }

    private static AuditFieldChange? Change(AuditedField field)
    {
        if (field.Property is not { } property)
            return null;

        var oldValue = field.Action == AuditAction.Created ? null : field.Original;
        var newValue = field.Action == AuditAction.Deleted ? null : property.CurrentValue;
        if (oldValue is null && newValue is null)
            return null;

        var change = field.IsValueExcluded
            ? AuditFieldChange.ValueExcluded(field.Field)
            : new AuditFieldChange(
                field.Field,
                ToAuditValue(property.Metadata, oldValue),
                ToAuditValue(property.Metadata, newValue));
        return change with { Row = field.Row?.ToAuditRow() };
    }

    internal static AuditValue? ToAuditValue(IProperty property, object? value)
    {
        if (value is null)
            return null;

        if (value is Enum enumValue)
            return AuditValue.FromString(enumValue.ToString());

        if (property.GetTypeMapping().Converter is { } converter)
            value = converter.ConvertToProvider(value);

        return value switch
        {
            null => (AuditValue?)null,
            string text => AuditValue.FromString(text),
            bool flag => AuditValue.FromBoolean(flag),
            Guid id => AuditValue.FromGuid(id),
            DateTimeOffset moment => AuditValue.FromDateTimeOffset(moment),
            DateTime moment => AuditValue.FromDateTimeOffset(new DateTimeOffset(moment.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(moment, DateTimeKind.Utc)
                : moment)),
            DateOnly date => AuditValue.FromDateOnly(date),
            decimal amount => AuditValue.FromDecimal(amount),
            long or int or short or byte or sbyte or ushort or uint => AuditValue.FromInt64(
                Convert.ToInt64(value, CultureInfo.InvariantCulture)),
            ulong number when number <= long.MaxValue => AuditValue.FromInt64((long)number),
            double number when Math.Abs(number) < 7.9e28 => AuditValue.FromDecimal((decimal)number),
            float number when Math.Abs(number) < 7.9e28f => AuditValue.FromDecimal((decimal)number),
            byte[] bytes => AuditValue.FromString(Convert.ToBase64String(bytes)),
            IFormattable formattable => AuditValue.FromString(formattable.ToString(null, CultureInfo.InvariantCulture)),
            _ => AuditValue.FromString(value.ToString() ?? string.Empty),
        };
    }
}
