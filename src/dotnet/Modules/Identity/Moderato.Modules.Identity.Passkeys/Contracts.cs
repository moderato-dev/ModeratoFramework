using System.ComponentModel.DataAnnotations;

namespace Moderato.Modules.Identity.Passkeys;

/// <summary>The passkeys of the signed-in user.</summary>
public sealed record OwnPasskeysResponse
{
    /// <summary>The user has a password of this app, which adding a passkey asks for.</summary>
    /// <example>true</example>
    public required bool IsAvailable { get; init; }

    /// <summary>A passkey is the second step after the password; false: a sign-in without a password.</summary>
    /// <example>false</example>
    public required bool IsSecondStep { get; init; }

    /// <summary>The passkeys, the oldest first.</summary>
    public required IReadOnlyList<OwnPasskey> Passkeys { get; init; }
}

/// <summary>A passkey of the signed-in user.</summary>
public sealed record OwnPasskey
{
    /// <summary>The key to remove it with.</summary>
    /// <example>pQECAyYgASFYIA</example>
    public required string PasskeyId { get; init; }

    /// <summary>The name the user gave it; empty: none.</summary>
    /// <example>Work laptop</example>
    public string? Name { get; init; }

    /// <summary>When the user added it.</summary>
    /// <example>2026-12-24T09:30:00+00:00</example>
    public required DateTimeOffset AddedAt { get; init; }
}

/// <summary>The password again, before a passkey is added.</summary>
public sealed record StartPasskeyRequest
{
    /// <summary>The password of the signed-in user.</summary>
    /// <example>Correct-horse-9</example>
    [Required]
    public required string CurrentPassword { get; init; }
}

/// <summary>What the browser needs to make a passkey.</summary>
public sealed record NewPasskeyResponse
{
    /// <summary>The options for <c>navigator.credentials.create</c>, as JSON text.</summary>
    /// <example>{"challenge":"…"}</example>
    public required string Options { get; init; }

    /// <summary>To send back with the passkey, within 10 minutes.</summary>
    /// <example>CfDJ8N…</example>
    public required string SetUpToken { get; init; }
}

/// <summary>Adds the passkey the browser made.</summary>
public sealed record AddPasskeyRequest
{
    /// <summary>The token of the start.</summary>
    /// <example>CfDJ8N…</example>
    [Required]
    public required string SetUpToken { get; init; }

    /// <summary>The answer of the browser, as JSON text.</summary>
    /// <example>{"id":"…"}</example>
    [Required]
    public required string Credential { get; init; }

    /// <summary>A name to recognise it by.</summary>
    /// <example>Work laptop</example>
    [MaxLength(PasskeyAccounts.MaxNameLength)]
    public string? Name { get; init; }
}

/// <summary>A passkey was added.</summary>
public sealed record PasskeyAddedResponse
{
    /// <summary>New recovery codes, shown this once: the passkey turned the second step on. Empty: none.</summary>
    /// <example>[]</example>
    public required IReadOnlyList<string> RecoveryCodes { get; init; }
}

/// <summary>The password again, before a passkey is removed.</summary>
public sealed record RemovePasskeyRequest
{
    /// <summary>The password of the signed-in user.</summary>
    /// <example>Correct-horse-9</example>
    [Required]
    public required string CurrentPassword { get; init; }
}
