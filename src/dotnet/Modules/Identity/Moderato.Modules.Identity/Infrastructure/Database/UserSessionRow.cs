namespace Moderato.Modules.Identity.Infrastructure.Database;

// A sign-in and the session it started. Open: not ended, not expired, and the user still has the stamp of the sign-in.
internal sealed class UserSessionRow
{
    public Guid Id { get; init; }

    public Guid UserId { get; init; }

    public required string SessionId { get; init; }

    // The user's at the sign-in: blocking the user or changing the password or roles gives the user another one.
    public Guid UserStamp { get; init; }

    public required string Scheme { get; init; }

    public string? UserAgent { get; init; }

    public string? IpAddress { get; init; }

    public DateTimeOffset SignedInAt { get; init; }

    public DateTimeOffset LastSeenAt { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? EndedAt { get; set; }
}
