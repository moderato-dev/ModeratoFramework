namespace Moderato.Auditing.Primitives.Tests;

public sealed class AnAuditRecord
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 30, 0, TimeSpan.Zero);

    private static AuditRecord AccountRenamed() => new()
    {
        Id = Guid.CreateVersion7(Now),
        ScopeId = new AuditScopeId(Guid.CreateVersion7(Now)),
        ScopeKey = "audit.accounts.renamed",
        ScopeParameters = new Dictionary<string, AuditValue> { ["accountName"] = "Holiday savings" },
        UserId = "user-42",
        TenantId = Guid.Parse(TestTenants.Acme),
        OccurredAt = Now,
        ModuleName = "banking",
        EntityType = "account",
        EntityId = "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47",
        Action = AuditAction.Changed,
        Changes = [new AuditFieldChange("name", "Savings", "Holiday savings"), AuditFieldChange.ValueExcluded("iban")],
    };

    [Fact]
    public void Identifies_who_by_user_id_only() => Assert.Equal("user-42", AccountRenamed().UserId);

    [Fact]
    public void Holds_the_field_changes_in_order() =>
        Assert.Equal(["name", "iban"], AccountRenamed().Changes.Select(change => change.Field));

    [Fact]
    public void Has_no_parameters_changes_parent_or_event_by_default()
    {
        var minimal = new AuditRecord
        {
            Id = Guid.CreateVersion7(Now),
            ScopeId = new AuditScopeId(Guid.CreateVersion7(Now)),
            ScopeKey = "audit.accounts.opened",
            OccurredAt = Now,
            ModuleName = "banking",
            EntityType = "account",
            EntityId = "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47",
            Action = AuditAction.Created,
        };

        Assert.Empty(minimal.ScopeParameters);
        Assert.Empty(minimal.Changes);
        Assert.Null(minimal.ParentScopeId);
        Assert.Null(minimal.EventKey);
        Assert.Null(minimal.TraceId);
    }
}
