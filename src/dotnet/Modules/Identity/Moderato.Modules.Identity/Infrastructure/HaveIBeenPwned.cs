using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Moderato.Modules.Identity.Infrastructure;

// The range search of Pwned Passwords: https://haveibeenpwned.com/API/v3#PwnedPasswords
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class HaveIBeenPwned(
    IHttpClientFactory clients,
    ILogger<HaveIBeenPwned> logger
)
{
    public const string HttpClientName = "Moderato.HaveIBeenPwned";

    private const int PrefixLength = 5;
    private const int MaxBytes = 1024 * 1024;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    // No log and no trace of the call: the address holds the beginning of the hash.
    public static void AddTo(IServiceCollection services)
    {
        services.AddSingleton<HaveIBeenPwned>();
        services.AddHttpClient(
                HttpClientName,
                client =>
                {
                    client.BaseAddress = new Uri("https://api.pwnedpasswords.com/");
                    client.Timeout = Timeout;
                    client.MaxResponseContentBufferSize = MaxBytes;
                    client.DefaultRequestHeaders.Add("Add-Padding", "true");
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("Moderato");
                })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ActivityHeadersPropagator = null,
                AllowAutoRedirect = false,
                UseCookies = false,
            })
            .RemoveAllLoggers();
    }

    public async Task<bool> ContainsAsync(string password)
    {
        var hash = Sha1(password);
        try
        {
            using var client = clients.CreateClient(HttpClientName);
            var found = await client.GetStringAsync(new Uri("range/" + hash[..PrefixLength], UriKind.Relative));
            return found.Split('\n').Any(line => IsMatch(line, hash.AsSpan(PrefixLength)));
        }
#pragma warning disable CA1031 // Whatever is wrong with the service: it never stops somebody from choosing a password.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            // Not the exception: its text can hold the address.
            LogNotChecked(logger, exception.GetType().Name);
            return false;
        }
    }

    // "<rest of the hash>:<times seen>"; the padding is seen 0 times.
    private static bool IsMatch(ReadOnlySpan<char> line, ReadOnlySpan<char> rest)
    {
        var colon = line.IndexOf(':');
        return colon >= 0
            && line[..colon].Equals(rest, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(line[(colon + 1)..].Trim(), CultureInfo.InvariantCulture, out var seen)
            && seen > 0;
    }

    [SuppressMessage(
        "Security",
        "CA5350",
        Justification = "The service is keyed by SHA-1; this hash is never stored.")]
    private static string Sha1(string password) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Have I Been Pwned did not answer ({Reason}): a new password is accepted without this check")]
    private static partial void LogNotChecked(ILogger logger, string reason);
}
