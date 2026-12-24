namespace Moderato.Context;

/// <summary>Where the work of a DI scope comes from: which application, over which channel, in which session and unit,
/// and for whom. Set by the edge, carried into messages and jobs; the audit records it. IDs only, never a
/// name.</summary>
public sealed record WorkOrigin
{
    /// <summary>An origin that says nothing: system work nobody started.</summary>
    public static WorkOrigin None { get; } = new();

    /// <summary>The app itself, or the API or MCP client that called it (its client ID).</summary>
    public string? Application { get; init; }

    /// <summary>How the work came in: one of <see cref="WorkChannels"/>.</summary>
    public string? Channel { get; init; }

    /// <summary>The ID of the sign-in session; the session keeps the IP address and the device.</summary>
    public string? SessionId { get; init; }

    /// <summary>The ID of the unit the work belongs to (ADR-0065).</summary>
    public Guid? UnitId { get; init; }

    /// <summary>The ID of the user <see cref="ICurrentUser.UserId"/> acts for: an AI, or an administrator who takes
    /// over.</summary>
    public string? ActingForUserId { get; init; }
}
