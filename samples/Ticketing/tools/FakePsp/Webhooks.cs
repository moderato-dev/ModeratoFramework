using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace FakePsp;

/// <summary>
/// Sends the signed notification: header <c>FakePsp-Signature: t=&lt;unix&gt;,v1=&lt;hex HMAC-SHA256(secret,
/// "t.body")&gt;</c>, once more after <see cref="FakePspSettings.RetryDelay"/> when the app does not answer 2xx (same
/// event ID: the app deduplicates).
/// </summary>
public sealed partial class Webhooks(
    HttpClient http,
    IOptions<FakePspSettings> settings,
    TimeProvider time,
    ILogger<Webhooks> logger
)
{
    public const string SignatureHeader = "FakePsp-Signature";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task SendAsync(
        CheckoutSession session,
        string type,
        string? reason,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        var body = JsonSerializer.Serialize(
            new Notification(
                $"evt_{Guid.NewGuid():N}",
                type,
                session.MerchantAccount,
                session.Id,
                session.Reference,
                reason),
            Json);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            if (await TrySendAsync(body, cancellationToken))
            {
                LogSent(logger, type, session.Id, attempt);
                return;
            }

            if (attempt == 1)
                await Task.Delay(settings.Value.RetryDelay, time, cancellationToken);
        }

        LogGaveUp(logger, type, session.Id);
    }

    private async Task<bool> TrySendAsync(string body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, settings.Value.CallbackUrl)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation(SignatureHeader, Sign(body));
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return true;

            LogRefused(logger, (int)response.StatusCode);
            return false;
        }
        catch (HttpRequestException exception)
        {
            LogUnreachable(logger, exception.Message);
            return false;
        }
    }

    private string Sign(string body)
    {
        var t = time.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var mac = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(settings.Value.WebhookSecret),
            Encoding.UTF8.GetBytes($"{t}.{body}"));
        return $"t={t},v1={Convert.ToHexStringLower(mac)}";
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Webhook {Type} for session {SessionId} delivered (attempt {Attempt})")]
    private static partial void LogSent(ILogger logger, string type, string sessionId, int attempt);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Webhook {Type} for session {SessionId} not delivered after the retry")]
    private static partial void LogGaveUp(ILogger logger, string type, string sessionId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The app answered the webhook with {Status}")]
    private static partial void LogRefused(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The app is unreachable: {Error}")]
    private static partial void LogUnreachable(ILogger logger, string error);
}
