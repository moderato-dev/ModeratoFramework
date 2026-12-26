using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Moderato.Modules.Identity.Passkeys;

// A passkey being added on the account page: the browser keeps the state, encrypted, for this user and a short time.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PasskeyAdditions(
    IDataProtectionProvider protection,
    TimeProvider time
)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly IDataProtector _protector = protection.CreateProtector("Moderato.Identity.NewPasskey");

    public string Protect(Guid userId, string state) => _protector.Protect(
        JsonSerializer.Serialize(new Addition(userId, state, time.GetUtcNow() + Lifetime)));

    public string? Read(Guid userId, string token)
    {
        try
        {
            var addition = JsonSerializer.Deserialize<Addition>(_protector.Unprotect(token));
            return addition is not null && addition.UserId == userId && addition.ExpiresAt > time.GetUtcNow()
                ? addition.State
                : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    private sealed record Addition(Guid UserId, string State, DateTimeOffset ExpiresAt);
}
