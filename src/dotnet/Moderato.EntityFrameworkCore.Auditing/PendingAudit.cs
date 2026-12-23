using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.Auditing;

internal sealed record AuditRecordHeader(
    AuditScopeId ScopeId,
    AuditScopeId? ParentScopeId,
    string ScopeKey,
    IReadOnlyDictionary<string, AuditValue> ScopeParameters,
    string? TraceId,
    string? UserId,
    string? TenantId,
    DateTimeOffset OccurredAt
);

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
        IsWaitingForTheSave = action != AuditAction.Deleted && entry.Properties.Any(p => p.IsTemporary);
    }

    public bool IsWaitingForTheSave { get; }

    public static PendingAudit? Capture(
        EntityEntry entry,
        AuditedEntity entity,
        string module,
        AuditLevel level,
        IAuditPolicy policy)
    {
        var action = entry.State switch
        {
            EntityState.Added => AuditAction.Created,
            EntityState.Deleted => AuditAction.Deleted,
            _ => AuditAction.Changed,   // Modified, or Unchanged with a changed owned value
        };

        var fields = new List<AuditedField>();
        Collect(entry, replaced: null, action, prefix: string.Empty, entity, module, policy, fields);

        // An owned value (OwnsOne, ADR-0050) is part of the row: its fields are "<navigation><Property>" (buyerEmail).
        foreach (var reference in entry.References)
        {
            if (reference.Metadata is not INavigation { IsOnDependent: false, TargetEntityType: var owned } navigation
                || !owned.IsOwned()
                || reference.TargetEntry is not { } value)
            {
                continue;
            }

            var valueAction = action == AuditAction.Deleted ? AuditAction.Deleted : value.State switch
            {
                EntityState.Added => AuditAction.Created,
                EntityState.Deleted => AuditAction.Deleted,
                EntityState.Modified => AuditAction.Changed,
                _ => (AuditAction?)null,
            };
            // A new instance in place of the loaded one (a record changed with "with"): EF Core deletes the old one and
            // adds the new one.
            var replaced = valueAction == AuditAction.Created ? Replaced(value) : null;
            if (replaced is not null)
                valueAction = AuditAction.Changed;
            if (valueAction is { } changed)
                Collect(value, replaced, changed, navigation.Name, entity, module, policy, fields);
        }

        return action == AuditAction.Changed && fields.Count == 0
            ? null
            : new PendingAudit(entry, entity, module, level, action, fields);
    }

    public static bool HasChangedOwnedValue(EntityEntry entry) =>
        entry.State == EntityState.Unchanged
        && entry.References
        .Any(reference => reference.Metadata is INavigation { IsOnDependent: false, TargetEntityType: var owned }
        && owned.IsOwned()
            && reference.TargetEntry is { State: EntityState.Added or EntityState.Modified or EntityState.Deleted });

    private static void Collect(
        EntityEntry entry,
        EntityEntry? replaced,
        AuditAction action,
        string prefix,
        AuditedEntity entity,
        string module,
        IAuditPolicy policy,
        List<AuditedField> fields)
    {
        foreach (var property in entry.Properties)
        {
            if (!IsAudited(property.Metadata) || (prefix.Length > 0 && property.Metadata.IsForeignKey()))
                continue;

            var field = entity.FieldName(prefix + property.Metadata.Name);
            var mode = policy.GetFieldMode(module, entity.EntityType, field);
            if (mode == AuditFieldMode.Ignored)
                continue;

            var original = action == AuditAction.Created ? null
                : replaced is not null ? replaced.Property(property.Metadata.Name).OriginalValue
                : property.OriginalValue;
            if (action == AuditAction.Changed
                && ((replaced is null && !property.IsModified) || property.Metadata.GetValueComparer().Equals(
                    original,
                    property.CurrentValue)))
            {
                continue;
            }

            fields.Add(
                new AuditedField(
                    property,
                    field,
                    mode == AuditFieldMode.ValueExcluded,
                    original,
                    IsRemoved: action == AuditAction.Deleted));
        }
    }

    private static EntityEntry? Replaced(EntityEntry value)
    {
        var key = value.Metadata.FindPrimaryKey();
        if (key is null)
            return null;

        return value.Context.ChangeTracker.Entries()
            .FirstOrDefault(other => other.State == EntityState.Deleted && other.Metadata == value.Metadata
            && key.Properties.All(
                property => Equals(
                    other.Property(property.Name).CurrentValue,
                    value.Property(property.Name).CurrentValue)));
    }

    public AuditRecord ToRecord(AuditRecordHeader header, Guid recordId) => new()
    {
        Id = recordId,
        ScopeId = header.ScopeId,
        ParentScopeId = header.ParentScopeId,
        ScopeKey = header.ScopeKey,
        ScopeParameters = header.ScopeParameters,
        TraceId = header.TraceId,
        UserId = header.UserId,
        TenantId = RowTenant() ?? header.TenantId,
        OccurredAt = header.OccurredAt,
        ModuleName = _module,
        EntityType = _entity.EntityType,
        EntityId = _entity.FormatId(_entry.Entity),
        Action = _action,
        Changes = _level >= AuditLevel.Full ? [.. _fields.Select(Change).OfType<AuditFieldChange>()] : [],
    };

    // Wins over the scope's tenant: host maintenance has none and the row names it. Null before the tenant write guard
    // has run.
    private string? RowTenant() =>
        _entry.Properties.FirstOrDefault(
            p => IsOwningTenant(
                p.Metadata))?.CurrentValue is TenantId { Value: { Length: > 0 } tenant } ? tenant : null;

    private AuditFieldChange? Change(AuditedField field)
    {
        var oldValue = _action == AuditAction.Created ? null : field.Original;
        var newValue = _action == AuditAction.Deleted || field.IsRemoved ? null : field.Property.CurrentValue;
        if (oldValue is null && newValue is null)
            return null;

        return field.IsValueExcluded
            ? AuditFieldChange.ValueExcluded(field.Field)
            : new AuditFieldChange(
                field.Field,
                ToAuditValue(field.Property.Metadata, oldValue),
                ToAuditValue(field.Property.Metadata, newValue));
    }

    // Technical columns are never field changes: keys (the entity ID), concurrency tokens, values the database
    // computes, the discriminator, the audit columns, the owning tenant (the record carries it).
    private static bool IsAudited(IProperty property) =>
        !property.IsPrimaryKey()
        && !property.IsConcurrencyToken
        && property.ValueGenerated != Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate
        && property != property.DeclaringType.ContainingEntityType.FindDiscriminatorProperty()
        && !(property.IsShadowProperty() && AuditColumns.IsAuditColumn(property.Name))
        && !IsOwningTenant(property);

    private static bool IsOwningTenant(IReadOnlyProperty property) =>
        property.IsShadowProperty() && property.ClrType == typeof(TenantId);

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

    private sealed record AuditedField(
        PropertyEntry Property,
        string Field,
        bool IsValueExcluded,
        object? Original,
        bool IsRemoved
    );
}
