namespace Moderato.AspNetCore.Bff;

/// <summary>What the user changed in the own profile since the sign-in, for <c>GET /bff/user</c>. The identity module
/// registers it with <c>AddAccountPage()</c>; without one the values of the sign-in are shown.</summary>
public interface IBffUserProfiles
{
    /// <summary>Finds the profile of a signed-in user, before the request has its tenant.</summary>
    /// <param name="userId">The <c>sub</c> of the session.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The profile; <see langword="null"/> when the user is not kept here.</returns>
    ValueTask<BffUserProfile?> FindAsync(string userId, CancellationToken ct);
}

/// <summary>The profile as the app shows it now.</summary>
/// <param name="Name">The display name.</param>
/// <param name="Email">The e-mail address, if known.</param>
/// <param name="Language">The language the user chose; <see langword="null"/>: the browser's.</param>
public sealed record BffUserProfile(string Name, string? Email, string? Language);
