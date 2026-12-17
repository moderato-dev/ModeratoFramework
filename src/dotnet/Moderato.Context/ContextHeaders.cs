namespace Moderato.Context;

/// <summary>The header names the carriers use, lowercase; one list so messaging, jobs and HTTP agree.</summary>
public static class ContextHeaders
{
    /// <summary>W3C trace context: the parent span.</summary>
    public const string TraceParent = "traceparent";

    /// <summary>W3C trace context: vendor state.</summary>
    public const string TraceState = "tracestate";

    /// <summary>The tenant ID (<c>Moderato.MultiTenancy</c>).</summary>
    public const string TenantId = "tenant-id";

    /// <summary>The user ID, never a token or a name.</summary>
    public const string UserId = "user-id";

    /// <summary>The ID of the audit scope the work was scheduled in (<c>Moderato.Auditing</c>).</summary>
    public const string AuditScopeId = "audit-scope-id";

    /// <summary>The key of that audit scope (<c>audit.accounts.opened</c>).</summary>
    public const string AuditScopeKey = "audit-scope-key";

    /// <summary>The formatting culture (<c>nl-BE</c>).</summary>
    public const string Culture = "culture";

    /// <summary>The UI culture: language of translated texts (<c>nl-BE</c>).</summary>
    public const string UICulture = "ui-culture";
}
