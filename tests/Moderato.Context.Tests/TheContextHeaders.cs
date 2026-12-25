namespace Moderato.Context.Tests;

public sealed class TheContextHeaders
{
    [Fact]
    public void Use_the_w3c_trace_context_names() =>
        Assert.Equal(("traceparent", "tracestate"), (ContextHeaders.TraceParent, ContextHeaders.TraceState));

    [Fact]
    public void Are_lowercase_kebab_case() =>
        Assert.Equal(["tenant-id", "unit-id", "user-id", "audit-scope-id", "audit-scope-key",
                "audit-scope-parameters", "audit-scope-extensions",
                "origin-application", "origin-channel", "origin-session-id", "origin-unit-id",
                "origin-acting-for-user-id", "system-actor", "triggered-by-user-id", "culture", "ui-culture"],
            [ContextHeaders.TenantId, ContextHeaders.UnitId, ContextHeaders.UserId, ContextHeaders.AuditScopeId,
                ContextHeaders.AuditScopeKey, ContextHeaders.AuditScopeParameters,
                ContextHeaders.AuditScopeExtensions, ContextHeaders.OriginApplication, ContextHeaders.OriginChannel,
                ContextHeaders.OriginSessionId, ContextHeaders.OriginUnitId, ContextHeaders.OriginActingForUserId,
                ContextHeaders.SystemActor, ContextHeaders.TriggeredByUserId,
                ContextHeaders.Culture, ContextHeaders.UICulture]);
}
