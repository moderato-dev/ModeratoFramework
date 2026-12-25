namespace Moderato.Modules.Identity.Contracts;

/// <summary>The profiles of the users in the tenant of the scope, for a module that writes to a person: the name, the
/// address, the language and time zone, and the app's own fields. Registered with <c>AddAccountPage()</c>.</summary>
public interface IUserProfiles
{
    /// <summary>Finds a profile.</summary>
    /// <param name="appUserId">The user (<c>ICurrentUser.UserId</c>).</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The profile, or <see langword="null"/> when this tenant has no such user.</returns>
    Task<UserProfileDetails?> FindAsync(Guid appUserId, CancellationToken cancellationToken);
}

/// <summary>The profile of a user.</summary>
public sealed record UserProfileDetails
{
    /// <summary>The user.</summary>
    public required Guid AppUserId { get; init; }

    /// <summary>The name shown in the app.</summary>
    public required string Name { get; init; }

    /// <summary>The e-mail address, if known.</summary>
    public string? Email { get; init; }

    /// <summary>Whether somebody confirmed that the address belongs to this person.</summary>
    public required bool IsEmailVerified { get; init; }

    /// <summary>The language the user chose; <see langword="null"/>: none.</summary>
    public string? Language { get; init; }

    /// <summary>The time zone the user chose (IANA); <see langword="null"/>: none.</summary>
    public string? TimeZone { get; init; }

    /// <summary>The app's own fields that have a value, by key.</summary>
    public required IReadOnlyDictionary<string, string> Fields { get; init; }
}
