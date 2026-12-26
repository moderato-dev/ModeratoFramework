using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.TwoFactor;

// The secrets that the authenticator apps share with this app: encrypted with the data protection keys of the host.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class AuthenticatorKeys(
    IDataProtectionProvider protection,
    TwoFactorSettings settings,
    TimeProvider time,
    ILogger<AuthenticatorKeys> logger
)
{
    private static readonly TimeSpan SetUpTime = TimeSpan.FromMinutes(15);

    private readonly IDataProtector _stored = protection.CreateProtector("Moderato.Identity.AuthenticatorKey");
    private readonly IDataProtector _new = protection.CreateProtector("Moderato.Identity.NewAuthenticatorKey");

    public string Protect(byte[] key) => _stored.Protect(Convert.ToBase64String(key));

    public byte[]? Read(string? stored)
    {
        if (stored is null)
            return null;

        try
        {
            return Convert.FromBase64String(_stored.Unprotect(stored));
        }
        catch (CryptographicException exception)
        {
            LogUnreadable(logger, exception);
            return null;
        }
    }

    // Nothing is stored until a code shows that the authenticator app has the key: the caller keeps the state.
    public NewAuthenticator Create(IdentityModuleUser user)
    {
        var key = Totp.CreateKey();
        var text = Totp.ToBase32(key);
        var app = Uri.EscapeDataString(settings.AppName);
        var account = Uri.EscapeDataString(user.UserName ?? user.DisplayName);
        var state = _new.Protect(JsonSerializer.Serialize(new NewKey(user.Id, key, time.GetUtcNow() + SetUpTime)));
        return new NewAuthenticator(text, $"otpauth://totp/{app}:{account}?secret={text}&issuer={app}", state);
    }

    public byte[]? ReadNew(IdentityModuleUser user, string state)
    {
        try
        {
            var created = JsonSerializer.Deserialize<NewKey>(_new.Unprotect(state));
            return created is not null && created.UserId == user.Id && created.ExpiresAt > time.GetUtcNow()
                ? created.Key
                : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "The key of an authenticator app cannot be read: the data protection key it was encrypted with is "
            + "gone. The user needs a way back")]
    private static partial void LogUnreadable(ILogger logger, Exception exception);

    private sealed record NewKey(Guid UserId, byte[] Key, DateTimeOffset ExpiresAt);
}

internal sealed record NewAuthenticator(string Key, string Uri, string State);
