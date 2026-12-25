using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Moderato.Modules.AuthorizationServer;

// Reads the document a client publishes at its client ID (draft-ietf-oauth-client-id-metadata-document).
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class ClientMetadataDocuments(
    IHttpClientFactory http,
    TimeProvider time,
    ILogger<ClientMetadataDocuments> logger
) : IDisposable
{
    public const string HttpClientName = "Moderato.ClientMetadataDocuments";

    private const int MaximumRefused = 10_000;

    private static readonly TimeSpan RefusedFor = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ShortestUse = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan UsualUse = TimeSpan.FromHours(1);
    private static readonly TimeSpan LongestUse = TimeSpan.FromDays(1);

    // Until when, by client ID and per instance: a host that does not answer is not asked again at every request.
    private readonly MemoryCache _refused = new(new MemoryCacheOptions { SizeLimit = MaximumRefused });

    // No redirects and no proxy: only the address that was checked is called.
    public static void AddHttpClient(IServiceCollection services) =>
        services.AddHttpClient(
                HttpClientName,
                client =>
                {
                    client.Timeout = Timeout;
                    client.MaxResponseContentBufferSize = ClientMetadata.MaxBytes;
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
                })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false,
                UseCookies = false,
                ConnectCallback = PublicAddresses.ConnectAsync,
            });

    // The exact text is the identity, so only its one normal form counts.
    public static bool IsAddress(string clientId) =>
        Uri.TryCreate(clientId, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.AbsoluteUri == clientId
        && ClientMetadata.HasPlainHost(uri)
        && uri.AbsolutePath != "/"
        && uri.Fragment.Length == 0
        && uri.UserInfo.Length == 0;

    // Null: not usable; the log says why.
    public async Task<(ClientMetadata Metadata, TimeSpan UseFor)?> ReadAsync(string clientId, CancellationToken ct)
    {
        if (_refused.TryGetValue(clientId, out DateTimeOffset until) && time.GetUtcNow() < until)
            return null;

        var read = await FetchAsync(clientId, ct);
        if (read is null)
        {
            _refused.Set(
                clientId,
                time.GetUtcNow() + RefusedFor,
                new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = RefusedFor });
        }

        return read;
    }

    public void Dispose() => _refused.Dispose();

    private async Task<(ClientMetadata Metadata, TimeSpan UseFor)?> FetchAsync(string clientId, CancellationToken ct)
    {
        try
        {
            using var client = http.CreateClient(HttpClientName);
            using var response = await client.GetAsync(new Uri(clientId), ct);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                Refused(logger, clientId, $"it answers {(int)response.StatusCode}", null);
                return null;
            }

            var json = JsonElement.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            var metadata = ClientMetadata.Read(json, out var problem);
            problem ??= ProblemOfDocument(json, clientId);
            if (metadata is null || problem is not null)
            {
                Refused(logger, clientId, problem, null);
                return null;
            }

            return (metadata, UseFor(response));
        }
        catch (Exception exception) when (!ct.IsCancellationRequested
            && exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            Refused(logger, clientId, "it cannot be read", exception);
            return null;
        }
    }

    private static string? ProblemOfDocument(JsonElement json, string clientId)
    {
        if (ClientMetadata.TextIn(json, "client_id") != clientId)
            return "its client_id is not its own address";

        return json.TryGetProperty("client_secret", out _)
            || (json.TryGetProperty("token_endpoint_auth_method", out _)
                && ClientMetadata.TextIn(json, "token_endpoint_auth_method") != "none")
                ? "it asks for a client secret or another client authentication than none"
                : null;
    }

    private static TimeSpan UseFor(HttpResponseMessage response)
    {
        var cache = response.Headers.CacheControl;
        if (cache is { NoStore: true } or { NoCache: true })
            return ShortestUse;

        var asked = cache?.MaxAge ?? UsualUse;
        return TimeSpan.FromTicks(Math.Clamp(asked.Ticks, ShortestUse.Ticks, LongestUse.Ticks));
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "The metadata document of client {ClientId} is refused: {Reason}.")]
    private static partial void Refused(ILogger logger, string clientId, string? reason, Exception? exception);
}
