using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.Abstractions;

/// <summary>One security event. IDs only: never a name, and never what somebody typed (it can be a
/// password).</summary>
/// <param name="Key">One of <see cref="SecurityEventKeys"/>, or an own key.</param>
public sealed record SecurityEvent(string Key)
{
    /// <summary>The user whose account it is about; <see langword="null"/> for an unknown user.</summary>
    public string? AccountUserId { get; init; }

    /// <summary>The user who did it; <see langword="null"/> when nobody is signed in, or a system did it.</summary>
    public string? UserId { get; init; }

    /// <summary>The tenant, if known; its administrators may see the event.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>The sign-in session, if there is one; default that of the current scope.</summary>
    public string? SessionId { get; init; }

    /// <summary>The channel; default that of the current scope. A sign-in happens before the request has one.</summary>
    public string? Channel { get; init; }

    /// <summary>The typed parameters of the key.</summary>
    public IReadOnlyDictionary<string, AuditValue> Parameters { get; init; } = new Dictionary<string, AuditValue>();
}
