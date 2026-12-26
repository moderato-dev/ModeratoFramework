namespace Moderato.Modules.Identity.Application;

// A stored user, as the page of one user needs it.
internal sealed record UserAccount
{
    public required Guid Id { get; init; }

    public required string DisplayName { get; init; }

    public string? UserName { get; init; }

    public string? Email { get; init; }

    public required bool IsEnabled { get; init; }

    public required bool HasPassword { get; init; }

    public required bool HasOneTimePassword { get; init; }

    public required bool HasTwoFactor { get; init; }

    public required IReadOnlyList<UserAccountLogin> Logins { get; init; }

    public DateTimeOffset? LastSignInAt { get; init; }

    public DateTimeOffset? RolesSyncedAt { get; init; }

    // An identity provider owns the account; one the app adds without a password yet is a local account.
    public bool IsExternal => !HasPassword && Logins.Count > 0;
}

internal sealed record UserAccountLogin(string Provider, string Key, string? DisplayName);
