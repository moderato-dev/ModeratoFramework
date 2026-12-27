namespace Moderato.Modules.Identity.Contracts.Responses;

/// <summary>The account of the signed-in user, for the account page.</summary>
public sealed record OwnAccountResponse
{
    /// <summary>The name shown in the app.</summary>
    /// <example>Ada Lovelace</example>
    public required string Name { get; init; }

    /// <summary>The name comes from the identity provider: it cannot be changed here.</summary>
    /// <example>false</example>
    public required bool IsNameReadOnly { get; init; }

    /// <summary>The e-mail address, if known.</summary>
    /// <example>ada@contoso.example</example>
    public string? Email { get; init; }

    /// <summary>Whether somebody confirmed that the address belongs to this person.</summary>
    /// <example>true</example>
    public required bool IsEmailVerified { get; init; }

    /// <summary>The user can ask for another address, which a mail confirms.</summary>
    /// <example>false</example>
    public required bool CanChangeEmail { get; init; }

    /// <summary>The language of the app for this user; empty: the browser's.</summary>
    /// <example>nl</example>
    public string? Language { get; init; }

    /// <summary>The languages the app has.</summary>
    /// <example>["en", "nl"]</example>
    public required IReadOnlyList<string> Languages { get; init; }

    /// <summary>The time zone of this user (IANA) for what the app sends; empty: not chosen.</summary>
    /// <example>Europe/Brussels</example>
    public string? TimeZone { get; init; }

    /// <summary>The app's own fields, in the order of the code.</summary>
    public required IReadOnlyList<OwnProfileField> Fields { get; init; }

    /// <summary>The app has avatars.</summary>
    /// <example>true</example>
    public required bool HasAvatars { get; init; }

    /// <summary>The avatar; empty: none.</summary>
    public OwnAvatar? Avatar { get; init; }

    /// <summary>The ways this user signs in with an account somewhere else.</summary>
    public required IReadOnlyList<OwnLogin> Logins { get; init; }

    /// <summary>Whether the user can add and remove logins here.</summary>
    /// <example>true</example>
    public required bool CanChangeLogins { get; init; }

    /// <summary>The rules of a new password; empty: this user signs in without a password.</summary>
    public OwnPasswordRules? Password { get; init; }

    /// <summary>The version to send as <c>If-Match</c>; 0 before the first change.</summary>
    /// <example>3</example>
    public required long Version { get; init; }
}

/// <summary>A field the app added to the profile, with the value of this user.</summary>
public sealed record OwnProfileField
{
    /// <summary>The key of the field.</summary>
    /// <example>jobTitle</example>
    public required string Key { get; init; }

    /// <summary>The label in the base language; a translation has the key <c>profile.&lt;key&gt;</c>.</summary>
    /// <example>Job title</example>
    public required string Label { get; init; }

    /// <summary>The most characters.</summary>
    /// <example>100</example>
    public required int MaxLength { get; init; }

    /// <summary>The profile cannot be saved without it.</summary>
    /// <example>false</example>
    public required bool IsRequired { get; init; }

    /// <summary>The value; empty: none.</summary>
    /// <example>Teller</example>
    public string? Value { get; init; }
}

/// <summary>The avatar of the signed-in user; the image is at <c>GET /account/avatar</c>.</summary>
public sealed record OwnAvatar
{
    /// <summary>The file; another one after every change.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d4a</example>
    public required Guid FileId { get; init; }

    /// <summary>The name of the file; empty: the image is still being stored, ask again in a moment.</summary>
    /// <example>ada.png</example>
    public string? FileName { get; init; }

    /// <summary>The size in bytes; empty: the image is still being stored.</summary>
    /// <example>48213</example>
    public long? Size { get; init; }
}

/// <summary>An account somewhere else that signs this user in.</summary>
public sealed record OwnLogin
{
    /// <summary>The login, to remove it.</summary>
    /// <example>9f86d081884c7d659a2feaa0c55ad015</example>
    public required string LoginId { get; init; }

    /// <summary>The sign-in scheme.</summary>
    /// <example>oidc</example>
    public required string Scheme { get; init; }

    /// <summary>The identity provider, when the scheme knows several.</summary>
    /// <example>https://login.example.com</example>
    public string? Issuer { get; init; }

    /// <summary>The name of the provider, if it has one.</summary>
    /// <example>Contoso</example>
    public string? Name { get; init; }
}

/// <summary>What a new password must have.</summary>
public sealed record OwnPasswordRules
{
    /// <summary>The fewest characters.</summary>
    /// <example>12</example>
    public required int MinLength { get; init; }

    /// <summary>The fewest different characters.</summary>
    /// <example>1</example>
    public required int MinUniqueCharacters { get; init; }

    /// <summary>At least one digit.</summary>
    /// <example>true</example>
    public required bool IsDigitRequired { get; init; }

    /// <summary>At least one lowercase letter.</summary>
    /// <example>true</example>
    public required bool IsLowercaseRequired { get; init; }

    /// <summary>At least one capital letter.</summary>
    /// <example>true</example>
    public required bool IsUppercaseRequired { get; init; }

    /// <summary>At least one symbol.</summary>
    /// <example>false</example>
    public required bool IsSymbolRequired { get; init; }
}
