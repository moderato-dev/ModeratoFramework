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

    /// <summary>The ID of the unit the work is in, without the units above it (<c>Moderato.Units</c>).</summary>
    public const string UnitId = "unit-id";

    /// <summary>The user ID, never a token or a name.</summary>
    public const string UserId = "user-id";

    /// <summary>The system actor (<see cref="ICurrentUser.SystemActor"/>); the message or job after it gets its
    /// own.</summary>
    public const string SystemActor = "system-actor";

    /// <summary>The user behind a system actor (<see cref="ICurrentUser.TriggeredByUserId"/>).</summary>
    public const string TriggeredByUserId = "triggered-by-user-id";

    /// <summary>The calling application (<see cref="WorkOrigin.Application"/>).</summary>
    public const string OriginApplication = "origin-application";

    /// <summary>The channel (<see cref="WorkOrigin.Channel"/>).</summary>
    public const string OriginChannel = "origin-channel";

    /// <summary>The sign-in session ID (<see cref="WorkOrigin.SessionId"/>).</summary>
    public const string OriginSessionId = "origin-session-id";

    /// <summary>The unit ID (<see cref="WorkOrigin.UnitId"/>).</summary>
    public const string OriginUnitId = "origin-unit-id";

    /// <summary>The user ID acted for (<see cref="WorkOrigin.ActingForUserId"/>).</summary>
    public const string OriginActingForUserId = "origin-acting-for-user-id";

    /// <summary>The ID of the audit scope the work was scheduled in (<c>Moderato.Auditing</c>).</summary>
    public const string AuditScopeId = "audit-scope-id";

    /// <summary>The key of that audit scope (<c>audit.accounts.opened</c>).</summary>
    public const string AuditScopeKey = "audit-scope-key";

    /// <summary>The category of that audit scope; missing for a change.</summary>
    public const string AuditScopeCategory = "audit-scope-category";

    /// <summary>The typed parameters of that audit scope's key, as JSON; missing without any.</summary>
    public const string AuditScopeParameters = "audit-scope-parameters";

    /// <summary>The app-specific data of that audit scope, as JSON.</summary>
    public const string AuditScopeExtensions = "audit-scope-extensions";

    /// <summary>The formatting culture (<c>nl-BE</c>).</summary>
    public const string Culture = "culture";

    /// <summary>The UI culture: language of translated texts (<c>nl-BE</c>).</summary>
    public const string UICulture = "ui-culture";
}
