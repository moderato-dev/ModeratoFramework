namespace Moderato.Modules.Identity.Contracts.Responses;

/// <summary>A sign-in of a user, and whether its session still works.</summary>
public sealed record UserSessionItem
{
    /// <summary>The key to end the session with.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d49</example>
    public required Guid UserSessionId { get; init; }

    /// <summary>The sign-in scheme.</summary>
    /// <example>local</example>
    public required string Scheme { get; init; }

    /// <summary>When the user signed in.</summary>
    /// <example>2026-12-01T08:30:00+00:00</example>
    public required DateTimeOffset SignedInAt { get; init; }

    /// <summary>The last request, some minutes exact.</summary>
    /// <example>2026-12-02T16:05:00+00:00</example>
    public required DateTimeOffset LastSeenAt { get; init; }

    /// <summary>Whether the user is still signed in there.</summary>
    /// <example>true</example>
    public required bool IsOpen { get; init; }

    /// <summary>Whether it is the session of this request: "this device".</summary>
    /// <example>false</example>
    public required bool IsCurrent { get; init; }

    /// <summary>How the browser named itself and its device; empty when the sign-in is too old to keep it.</summary>
    /// <example>Mozilla/5.0 (Windows NT 10.0; Win64; x64) Firefox/147.0</example>
    public string? UserAgent { get; init; }

    /// <summary>The IP address at the sign-in; empty when the sign-in is too old to keep it.</summary>
    /// <example>203.0.113.7</example>
    public string? IpAddress { get; init; }
}
