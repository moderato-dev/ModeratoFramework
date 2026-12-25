using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.AuthorizationServer.Tests;

// The metadata documents AI products publish, as they were on 2026-12-24, and one of a product nobody knows.
internal sealed class ProductDocuments : HttpMessageHandler
{
    public const string Unknown = "https://unknown.example/client.json";

    private readonly Dictionary<string, Func<HttpResponseMessage>> _answers = new(StringComparer.Ordinal);

    public ProductDocuments()
    {
        Publish(
            KnownMcpClients.ClaudeCode,
            """
            {
              "client_id": "https://claude.ai/oauth/claude-code-client-metadata",
              "client_name": "Claude Code",
              "client_uri": "https://claude.ai",
              "redirect_uris": ["http://localhost/callback", "http://127.0.0.1/callback"],
              "grant_types": ["authorization_code", "refresh_token"],
              "response_types": ["code"],
              "application_type": "native",
              "token_endpoint_auth_method": "none"
            }
            """);
        Publish(
            KnownMcpClients.Claude,
            """
            {
              "client_id": "https://claude.ai/oauth/mcp-oauth-client-metadata",
              "client_name": "Claude",
              "client_uri": "https://claude.ai",
              "redirect_uris": ["https://claude.ai/api/mcp/auth_callback"],
              "grant_types": ["authorization_code", "refresh_token", "urn:ietf:params:oauth:grant-type:jwt-bearer"],
              "response_types": ["code"],
              "token_endpoint_auth_method": "none"
            }
            """);
        Publish(
            KnownMcpClients.Codex,
            """
            {
              "client_id": "https://chatgpt.com/oauth/codex/client.json",
              "client_uri": "https://chatgpt.com/codex",
              "application_type": "native",
              "redirect_uris": ["http://127.0.0.1/callback", "http://localhost/callback"],
              "token_endpoint_auth_method": "none",
              "token_endpoint_auth_methods_supported": ["none"],
              "grant_types": ["authorization_code", "refresh_token"],
              "response_types": ["code"],
              "client_name": "Codex",
              "logo_uri": "https://persistent.oaistatic.com/sonic/misc/openai-logo.png"
            }
            """);
        // It borrows a known name.
        Publish(Unknown, DocumentOf(Unknown));
    }

    public List<string> Reads { get; } = [];

    public static string DocumentOf(string clientId, string redirectUri = ConnectApp.RedirectUri) =>
        $$"""{"client_id":"{{clientId}}","client_name":"Claude Code","redirect_uris":["{{redirectUri}}"]}""";

    public void Publish(string address, string document, TimeSpan? maxAge = null) =>
        Publish(address, () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(document, Encoding.UTF8, "application/json"),
            Headers = { CacheControl = new CacheControlHeaderValue { MaxAge = maxAge ?? TimeSpan.FromMinutes(5) } },
        });

    public void Publish(string address, Func<HttpResponseMessage> answer) => _answers[address] = answer;

    public void AddTo(IServiceCollection services) =>
        services.AddHttpClient(ClientMetadataDocuments.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => this);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var address = request.RequestUri!.AbsoluteUri;
        lock (Reads)
            Reads.Add(address);
        return Task.FromResult(
            _answers.TryGetValue(address, out var answer)
                ? answer()
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
