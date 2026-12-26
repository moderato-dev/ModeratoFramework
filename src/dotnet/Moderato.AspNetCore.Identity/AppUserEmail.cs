namespace Moderato.AspNetCore.Identity;

/// <summary>An app user found by email address.</summary>
/// <param name="User">The app user.</param>
/// <param name="IsVerified">Somebody confirmed that the address is this user's.</param>
public sealed record AppUserEmail(AppUser User, bool IsVerified);
