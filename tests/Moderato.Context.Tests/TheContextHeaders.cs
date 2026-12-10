namespace Moderato.Context.Tests;

public sealed class TheContextHeaders
{
    [Fact]
    public void Use_the_w3c_trace_context_names() =>
        Assert.Equal(("traceparent", "tracestate"), (ContextHeaders.TraceParent, ContextHeaders.TraceState));

    [Fact]
    public void Are_lowercase_kebab_case() =>
        Assert.Equal(["tenant-id", "user-id", "audit-scope-id", "audit-scope-key", "culture", "ui-culture"],
            [ContextHeaders.TenantId, ContextHeaders.UserId, ContextHeaders.AuditScopeId, ContextHeaders.AuditScopeKey,
                ContextHeaders.Culture, ContextHeaders.UICulture]);
}
