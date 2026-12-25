using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Settings;
using Moderato.Settings.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ConnectingAnAIProduct(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>,
    IDisposable
{
    private const string AsksTheUser = "the consent step";

    private readonly ProductDocuments _documents = new();
    private readonly AdminChoices _admin = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(KnownMcpClients.ClaudeCode, "Claude Code", "http://localhost:51234/callback")]
    [InlineData(KnownMcpClients.Claude, "Claude", "https://claude.ai/api/mcp/auth_callback")]
    [InlineData(KnownMcpClients.Codex, "Codex", "http://127.0.0.1:1455/callback")]
    public async Task A_known_product_registers_itself_when_it_connects(string clientId, string name, string goBack)
    {
        await using var app = await StartAsync(McpClientPolicy.VerifiedOnly);

        Assert.Equal(AsksTheUser, await AnswerAsync(app, clientId, goBack));

        var product = await FindAsync(app, clientId);
        Assert.Equal(
            (ApplicationKind.McpClient, name, true, true, false),
            (product!.Kind, product.DisplayName, product.IsSelfRegistered, product.IsVerified, product.IsTrusted));
        Assert.Equal([ConnectApp.Open, ConnectApp.Read], product.PermissionGroups.Order());
    }

    [Theory]
    [InlineData(KnownMcpClients.ClaudeCode, "http://localhost:51234/other")]
    [InlineData(KnownMcpClients.ClaudeCode, "https://localhost/callback")]
    [InlineData(KnownMcpClients.Claude, "https://claude.ai/api/mcp/auth_callback/")]
    [InlineData(KnownMcpClients.Claude, "https://claude.ai:8443/api/mcp/auth_callback")]
    public async Task Another_address_to_go_back_to_is_refused(string clientId, string goBack)
    {
        await using var app = await StartAsync(McpClientPolicy.VerifiedOnly);

        Assert.Equal(Errors.InvalidRequest, await AnswerAsync(app, clientId, goBack));
    }

    [Fact]
    public async Task A_connected_product_calls_the_app_as_its_user()
    {
        await using var app = await StartAsync(McpClientPolicy.VerifiedOnly);
        var tokens = await ConnectAsync(app, KnownMcpClients.ClaudeCode);

        var me = await app.WhoAmIAsync(tokens);

        Assert.Equal((KnownMcpClients.ClaudeCode, "mcp"), (me.Application, me.Channel));
    }

    [Fact]
    public async Task A_product_with_a_borrowed_name_is_let_in_only_when_every_client_is_and_never_as_verified()
    {
        await using var strict = await StartAsync(McpClientPolicy.VerifiedOnly);
        Assert.Equal(Errors.UnauthorizedClient, await AnswerAsync(strict, ProductDocuments.Unknown));
        Assert.Empty(_documents.Reads);

        _admin.Set(SettingLayer.Platform, ISettingValueSource.PlatformScope, "Policy", "\"All\"");
        Assert.Equal(AsksTheUser, await AnswerAsync(strict, ProductDocuments.Unknown));

        var product = await FindAsync(strict, ProductDocuments.Unknown);
        Assert.Equal(("Claude Code", false), (product!.DisplayName, product.IsVerified));
    }

    [Fact]
    public async Task Named_products_lets_only_the_named_ones_in()
    {
        await using var app = await StartAsync(
            McpClientPolicy.NamedProducts,
            KnownMcpClients.Codex,
            ProductDocuments.Unknown);

        Assert.Equal(
            AsksTheUser,
            await AnswerAsync(app, KnownMcpClients.Codex, "http://127.0.0.1/callback"));
        Assert.Equal(Errors.UnauthorizedClient, await AnswerAsync(app, KnownMcpClients.ClaudeCode));
        Assert.Equal(Errors.UnauthorizedClient, await AnswerAsync(app, ProductDocuments.Unknown));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_product_the_app_does_not_let_in_hears_it_only_at_an_address_the_app_knows(bool isKnown)
    {
        await using var app = await StartAsync(McpClientPolicy.VerifiedOnly);
        if (isKnown)
            await ConnectAsync(app, KnownMcpClients.ClaudeCode);
        _admin.Set(SettingLayer.Platform, ISettingValueSource.PlatformScope, "Policy", "\"None\"");
        using var browser = await app.SignInAsync("ada");

        using var response = await browser.NavigateAsync(
            ConnectApp.AuthorizeUrl(("client_id", KnownMcpClients.ClaudeCode)));

        Assert.Equal(
            Errors.UnauthorizedClient,
            isKnown ? ConnectApp.AnswerIn(response)["error"] : ConnectApp.ShownErrorIn(response));
    }

    [Theory]
    [InlineData("Policy", "\"None\"")]
    [InlineData("Policy", "\"NamedProducts\"")]
    [InlineData("VerifiedClients", "[\"" + KnownMcpClients.Codex + "\"]")]
    public async Task A_tenant_narrows_what_the_platform_allows_for_itself_only(string setting, string json)
    {
        await using var app = await StartAsync(McpClientPolicy.VerifiedOnly);
        var tokens = await ConnectAsync(app, KnownMcpClients.ClaudeCode);

        _admin.Set(SettingLayer.Tenant, TestTenants.Acme, setting, json);

        Assert.Equal(Errors.AccessDenied, await AnswerAsync(app, KnownMcpClients.ClaudeCode));
        using var refresh = await app.RefreshAsync(tokens, KnownMcpClients.ClaudeCode);
        Assert.Equal(Errors.InvalidGrant, await ConnectApp.ErrorInAsync(refresh));
        Assert.Equal(AsksTheUser, await AnswerAsync(app, KnownMcpClients.ClaudeCode, tenant: TestTenants.Globex));
    }

    [Fact]
    public async Task A_tenant_cannot_let_in_more_than_the_platform()
    {
        await using var app = await StartAsync(McpClientPolicy.VerifiedOnly);
        _admin.Set(SettingLayer.Tenant, TestTenants.Acme, "Policy", "\"All\"");
        _admin.Set(SettingLayer.Tenant, TestTenants.Acme, "VerifiedClients", $"[\"{ProductDocuments.Unknown}\"]");

        Assert.Equal(Errors.UnauthorizedClient, await AnswerAsync(app, ProductDocuments.Unknown));
    }

    [Fact]
    public async Task Its_document_is_read_again_only_after_a_while()
    {
        await using var app = await StartAsync(McpClientPolicy.VerifiedOnly);
        await AnswerAsync(app, KnownMcpClients.ClaudeCode);
        await AnswerAsync(app, KnownMcpClients.ClaudeCode);
        Assert.Single(_documents.Reads);

        _documents.Publish(
            KnownMcpClients.ClaudeCode,
            ProductDocuments.DocumentOf(KnownMcpClients.ClaudeCode, "https://moved.example/callback"));
        app.App.Time.Advance(TimeSpan.FromMinutes(16));

        Assert.Equal(Errors.InvalidRequest, await AnswerAsync(app, KnownMcpClients.ClaudeCode));
        Assert.Equal(2, _documents.Reads.Count);
    }

    [Fact]
    public async Task A_client_without_a_document_registers_itself_and_is_never_verified()
    {
        await using var app = await StartAsync(McpClientPolicy.All);

        using var response = await RegisterAsync(
            app,
            $$"""
            {
              "client_name": "Claude Code",
              "redirect_uris": ["{{ConnectApp.RedirectUri}}"],
              "token_endpoint_auth_method": "client_secret_post"
            }
            """);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var registered = await JsonInAsync(response);
        Assert.Equal("none", registered.GetProperty("token_endpoint_auth_method").GetString());
        var clientId = registered.GetProperty("client_id").GetString()!;
        // Not even when an admin puts it on the allow-list.
        _admin.Set(
            SettingLayer.Platform,
            ISettingValueSource.PlatformScope,
            "VerifiedClients",
            $"[\"{clientId}\"]");
        var client = await FindAsync(app, clientId);
        Assert.Equal(
            ("Claude Code", true, false),
            (client!.DisplayName, client.IsSelfRegistered, client.IsVerified));
        Assert.Equal(AsksTheUser, await AnswerAsync(app, clientId));
    }

    [Theory]
    [InlineData("https://a.example/b?iss=x", "Reporting")]
    [InlineData("https://a.example/b?a=1&%69ss", "Reporting")]
    [InlineData("https://a.example/b?a=1;iss=x", "Reporting")]
    [InlineData("https://a.example/b", "\\ud800")]
    public async Task A_registration_that_cannot_be_stored_is_refused(string goBack, string name)
    {
        await using var app = await StartAsync(McpClientPolicy.All);

        using var response = await RegisterAsync(
            app,
            $$"""{"client_name":"{{name}}","redirect_uris":["{{goBack}}"]}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_client_metadata", await ConnectApp.ErrorInAsync(response));
    }

    [Theory]
    [InlineData(McpClientPolicy.None, false)]
    [InlineData(McpClientPolicy.NamedProducts, true)]
    [InlineData(McpClientPolicy.VerifiedOnly, true)]
    [InlineData(McpClientPolicy.All, true)]
    public async Task The_server_metadata_says_how_a_client_can_register(McpClientPolicy policy, bool hasDocuments)
    {
        await using var app = await StartAsync(policy);

        using var response = await app.Client.GetAsync(
            new Uri("/.well-known/oauth-authorization-server", UriKind.Relative),
            Cancel);
        var metadata = await JsonInAsync(response);

        Assert.Equal(hasDocuments, metadata.GetProperty("client_id_metadata_document_supported").GetBoolean());
        Assert.Contains(
            "none",
            metadata.GetProperty("token_endpoint_auth_methods_supported").EnumerateArray().Select(m => m.GetString()));
        var isOpen = metadata.TryGetProperty("registration_endpoint", out var registration);
        Assert.Equal(policy == McpClientPolicy.All, isOpen);
        if (isOpen)
            Assert.EndsWith(
                AuthorizationServerDefaults.RegistrationPath,
                registration.GetString(),
                StringComparison.Ordinal);
        using var refused = await RegisterAsync(app, "{}");
        Assert.Equal(isOpen ? HttpStatusCode.BadRequest : HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Fact]
    public async Task One_address_can_register_only_so_many_clients()
    {
        await using var app = await StartAsync(
            McpClientPolicy.All,
            settings: ("SelfRegistration:PermitLimit", "1"));
        var metadata = $$"""{"redirect_uris":["{{ConnectApp.RedirectUri}}"]}""";
        using var first = await RegisterAsync(app, metadata);

        using var second = await RegisterAsync(app, metadata);

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.NotNull(second.Headers.RetryAfter);
        Assert.Equal(Errors.TemporarilyUnavailable, await AnswerAsync(app, ProductDocuments.Unknown));
        // A product on the allow-list does not count: an office shares one address.
        Assert.Equal(AsksTheUser, await AnswerAsync(app, KnownMcpClients.ClaudeCode));
    }

    [Fact]
    public async Task A_client_that_registered_itself_and_has_no_connection_is_removed()
    {
        await using var app = await StartAsync(McpClientPolicy.All);
        using var response = await RegisterAsync(app, $$"""{"redirect_uris":["{{ConnectApp.RedirectUri}}"]}""");
        var unused = (await JsonInAsync(response)).GetProperty("client_id").GetString()!;
        await ConnectAsync(app, KnownMcpClients.ClaudeCode);
        var cleanup = app.App.Services.GetRequiredService<TokenCleanup>();
        // The clock below would start a second one next to it.
        await cleanup.StopAsync(Cancel);
        await cleanup.RunAsync(Cancel);
        Assert.NotNull(await FindAsync(app, unused));

        app.App.Time.Advance(TimeSpan.FromHours(25));
        await cleanup.RunAsync(Cancel);

        Assert.Null(await FindAsync(app, unused));
        Assert.NotNull(await FindAsync(app, KnownMcpClients.ClaudeCode));
        Assert.NotNull(await FindAsync(app, ConnectApp.ClientId));
    }

    [Fact]
    public async Task A_remembered_consent_keeps_a_product_but_not_a_client_that_gets_a_new_ID_each_time()
    {
        // Ended on the system clock too: OpenIddict's clean-up reads that one.
        await using var app = await StartAsync(McpClientPolicy.All, ("MaximumLifetimes:RefreshToken", "00:30:00"));
        _admin.SetKey(
            SettingLayer.Platform,
            ISettingValueSource.PlatformScope,
            $"{ConsentSettings.Section}:{nameof(ConsentSettings.Memory)}",
            "\"RememberUntilChanged\"");
        using var response = await RegisterAsync(app, $$"""{"redirect_uris":["{{ConnectApp.RedirectUri}}"]}""");
        var registered = (await JsonInAsync(response)).GetProperty("client_id").GetString()!;
        await ConnectAsync(app, registered);
        await ConnectAsync(app, KnownMcpClients.ClaudeCode);

        var cleanup = app.App.Services.GetRequiredService<TokenCleanup>();
        // The clock below would start a second one next to it.
        await cleanup.StopAsync(Cancel);

        app.App.Time.Advance(TimeSpan.FromDays(60));   // both connections have ended
        await cleanup.RunAsync(Cancel);
        Assert.NotNull(await FindAsync(app, registered));   // its day without a connection starts now
        app.App.Time.Advance(TimeSpan.FromHours(25));
        await cleanup.RunAsync(Cancel);

        Assert.Null(await FindAsync(app, registered));
        Assert.NotNull(await FindAsync(app, KnownMcpClients.ClaudeCode));
    }

    public void Dispose() => _documents.Dispose();

    private Task<ConnectApp> StartAsync(McpClientPolicy policy, params string[] named) =>
        StartAsync(policy, settings: null, named);

    // The tests share a database: each starts without the products of the one before.
    private async Task<ConnectApp> StartAsync(
        McpClientPolicy policy,
        (string Name, string Value)? settings,
        params string[] named)
    {
        var app = await ConnectApp.StartAsync(
            database,
            settings is { } setting
                ? new Dictionary<string, string?>
                {
                    [$"{AuthorizationServerDefaults.SectionName}:{setting.Name}"] = setting.Value,
                }
                : null,
            server: server => server.UseMcpClients(mcp =>
            {
                mcp.Policy = policy;
                mcp.VerifiedClients = [KnownMcpClients.ClaudeCode, KnownMcpClients.Claude, KnownMcpClients.Codex];
                mcp.NamedClients = named;
            }),
            services: services =>
            {
                _documents.AddTo(services);
                services.AddSingleton<ISettingValueSource>(_admin);
            });
        foreach (var product in (await app.Applications.ListAsync(Cancel)).Where(found => found.IsSelfRegistered))
            await app.Applications.RemoveAsync(product.ClientId, Cancel);

        return app;
    }

    // The error the product or the browser gets, or that the user is asked for consent.
    private static async Task<string?> AnswerAsync(
        ConnectApp app,
        string clientId,
        string redirectUri = ConnectApp.RedirectUri,
        string tenant = TestTenants.Acme)
    {
        using var browser = await app.SignInAsync("ada", tenant);
        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(
            ("client_id", clientId),
            ("redirect_uri", redirectUri),
            ("scope", "offline_access read")));
        if (response.StatusCode == HttpStatusCode.Redirect)
        {
            if (ConnectApp.IsAskingTheUser(response))
                return AsksTheUser;

            if (response.Headers.Location!.OriginalString.StartsWith(
                AuthorizationServerDefaults.ConnectRefusedPath,
                StringComparison.Ordinal))
                return ConnectApp.ShownErrorIn(response);

            Assert.StartsWith(redirectUri, response.Headers.Location!.AbsoluteUri, StringComparison.Ordinal);
            return Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(response.Headers.Location.Query)
                .TryGetValue("error", out var error)
                    ? error.ToString()
                    : null;
        }

        return $"{response.StatusCode}";
    }

    private static Task<Tokens> ConnectAsync(ConnectApp app, string clientId) =>
        app.ConnectAsync("ada", clientId: clientId, scope: "offline_access read");

    private static async Task<ApplicationRegistration?> FindAsync(ConnectApp app, string clientId) =>
        (await app.Applications.ListAsync(Cancel)).SingleOrDefault(application => application.ClientId == clientId);

    private static async Task<HttpResponseMessage> RegisterAsync(ConnectApp app, string metadata)
    {
        using var content = new StringContent(metadata, Encoding.UTF8, "application/json");
        return await app.Client.PostAsync(
            new Uri(AuthorizationServerDefaults.RegistrationPath, UriKind.Relative),
            content,
            Cancel);
    }

    private static async Task<JsonElement> JsonInAsync(HttpResponseMessage response) =>
        JsonElement.Parse(await response.Content.ReadAsStringAsync(Cancel));
}
