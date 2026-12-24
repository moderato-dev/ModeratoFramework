using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Security.KeyVault.Secrets;

namespace Moderato.Settings.AzureKeyVault.Tests;

// The part of the Key Vault REST API the store uses, soft delete included: a deleted name is refused until recovered.
internal sealed class FakeKeyVault : HttpMessageHandler
{
    public static readonly Uri Uri = new("https://kv-shop.vault.azure.net/");

    private readonly Dictionary<string, JsonObject> _deleted = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, JsonObject> Secrets { get; } = new(StringComparer.OrdinalIgnoreCase);

    // Requests that still answer "being deleted" after a delete, as the real vault does for some seconds.
    public int DeletionDelay { get; set; }

    public SecretClient CreateClient()
    {
        var options = new SecretClientOptions { Transport = new HttpClientTransport(new HttpClient(this)) };
        options.Retry.MaxRetries = 0;
        return new SecretClient(Uri, new FakeCredential(), options);
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Headers.Authorization is null)
        {
            var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
            challenge.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue(
                "Bearer",
                "authorization=\"https://login.microsoftonline.com/tenant\", resource=\"https://vault.azure.net\""));
            return challenge;
        }

        var segments = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
        var name = segments[1];
        return (request.Method.Method, segments[0], segments.ElementAtOrDefault(2)) switch
        {
            ("PUT", "secrets", _) => Set(
                name,
                (await request.Content!.ReadFromJsonAsync<JsonObject>(cancellationToken))!),
            ("GET", "secrets", _) => Secrets.TryGetValue(name, out var secret) ? Ok(secret) : Error(404),
            ("DELETE", "secrets", _) => Move(name, Secrets, _deleted),
            ("POST", "deletedsecrets", "recover") => DeletionDelay-- > 0
                ? Error(409)
                : Move(name, _deleted, Secrets),
            _ => throw new NotSupportedException($"{request.Method} {request.RequestUri}"),
        };
    }

    private HttpResponseMessage Set(string name, JsonObject secret)
    {
        if (_deleted.ContainsKey(name))
            return Error(409);

        secret["id"] = $"{Uri}secrets/{name}/1";
        Secrets[name] = secret;
        return Ok(secret);
    }

    private static HttpResponseMessage Move(
        string name,
        Dictionary<string, JsonObject> from,
        Dictionary<string, JsonObject> to)
    {
        if (!from.Remove(name, out var secret))
            return Error(404);

        to[name] = secret;
        return Ok(secret);
    }

    private static HttpResponseMessage Ok(JsonObject secret) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(secret) };

    private static HttpResponseMessage Error(int status) => new((HttpStatusCode)status)
    {
        Content = JsonContent.Create(new { error = new { code = "Fake", message = "Refused by the fake vault." } }),
    };

    private sealed class FakeCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            new("token", DateTimeOffset.MaxValue);

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext,
            CancellationToken cancellationToken) => new(GetToken(requestContext, cancellationToken));
    }
}
