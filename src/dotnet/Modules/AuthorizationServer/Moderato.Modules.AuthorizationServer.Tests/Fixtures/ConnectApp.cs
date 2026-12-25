using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

// An app that is its own authorization server, with an application `desktop`, permission groups `read` and `open`, an
// endpoint that takes an access token (Me) and one that takes a session or a token (Accounts: permission to open).
internal sealed class ConnectApp : IAsyncDisposable
{
    public const string ClientId = "desktop";
    public const string RedirectUri = "http://127.0.0.1:4711/callback";
    public const string Me = "/api/me";
    public const string Accounts = "/api/accounts";
    public const string Read = "read";
    public const string Open = "open";

    private const string Verifier = "a-code-verifier-of-at-least-forty-three-characters";

    private readonly IdentityApp _app;

    private ConnectApp(IdentityApp app, HttpClient client) => (_app, Client) = (app, client);

    // A program, not a browser: no cookies, no redirects.
    public HttpClient Client { get; }

    public IdentityApp App => _app;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<ConnectApp> StartAsync(
        AuthorizationServerDatabase database,
        IReadOnlyDictionary<string, string?>? settings = null,
        IAppUserStore? users = null,
        Action<AuthorizationServerModuleBuilder>? server = null,
        bool isMultiTenant = true,
        Action<TenantResolutionBuilder>? tenants = null,
        Action<IServiceCollection>? services = null,
        Action<IHostApplicationBuilder>? arrange = null,
        Action<IEndpointRouteBuilder>? map = null)
    {
        var app = await IdentityApp.StartAsync(
            settings: new Dictionary<string, string?>(IdentityApp.OpenSignIn)
            {
                ["Moderato:AuthorizationServer:RememberTokenCheckFor"] = "00:00:00",
                ["Moderato:AuthorizationServer:MaximumLifetimes:AccessToken"] = "01:00:00",
                ["Moderato:AuthorizationServer:MaximumLifetimes:RefreshToken"] = "30.00:00:00",
                ["Moderato:AuthorizationServer:MaximumLifetimes:UnusedRefreshToken"] = "30.00:00:00",
            },
            store: builder => builder.Services.AddSingleton(users ?? new InMemoryAppUserStore()),
            isMultiTenant: isMultiTenant,
            tenants: tenants,
            hasTenantInPath: tenants is not null,
            arrange: builder =>
            {
                builder.Configuration.AddInMemoryCollection(settings ?? new Dictionary<string, string?>());
                builder.AddAuthorizationServerModule(module =>
                {
                    module.UseSqlServer(database.Database.ConnectionString)
                        .AddPermissionGroup(Read, IdentityApp.ReadAccounts)
                        .AddPermissionGroup(Open, IdentityApp.OpenAccounts);
                    module.UseMcpClients(mcp => mcp.Policy = McpClientPolicy.All);
                    module.UseConsentMemory(ConsentMemory.AlwaysAsk);
                    module.UseNewConnectionNotice(NewConnectionNotice.None);
                    server?.Invoke(module);
                });
                services?.Invoke(builder.Services);
                arrange?.Invoke(builder);
            },
            map: app =>
            {
                app.MapGet(Me, WhoAmI).RequireAccessToken();
                app.MapPost(Accounts, WhoAmI).RequireBffCsrfHeader().RequireAuthorization(IdentityApp.OpenAccounts)
                    .AcceptAccessToken();
                app.MapGroup("").RequireBffCsrfHeader().MapModules();
                map?.Invoke(app);
            });
        var client = ((TestServer)app.Services.GetRequiredService<IServer>()).CreateClient();
        client.BaseAddress = Browser.Origin;
        var started = new ConnectApp(app, client);
        await started.RegisterAsync(Desktop);
        return started;
    }

    public static ApplicationRegistration Desktop { get; } = new(ClientId, ApplicationKind.ApiClient)
    {
        RedirectUris = [new Uri(RedirectUri)],
        PermissionGroups = [Read, Open],
        IsTrusted = true,
    };

    public IApplications Applications => App.Services.GetRequiredService<IApplications>();

    public Task RegisterAsync(ApplicationRegistration application) => Applications.RegisterAsync(application, Cancel);

    // Straight in OpenIddict: a client that was not registered through IApplications.
    public async Task RegisterClientAsync(string clientId, string consentType, TimeSpan? accessTokenLifetime = null)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        if (await applications.FindByClientIdAsync(clientId, Cancel) is not null)
            return;

        var client = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientType = ClientTypes.Public,
            ConsentType = consentType,
            RedirectUris = { new Uri(RedirectUri) },
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.Revocation,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
            },
        };
        if (accessTokenLifetime is { } lifetime)
            client.SetAccessTokenLifetime(lifetime);
        await applications.CreateAsync(client, Cancel);
    }

    public Task<Browser> SignInAsync(string user, string? tenant = TestTenants.Acme) =>
        App.SignedInBrowserAsync(
            tenant is null
                ? new FakeOidcUser(user, user)
                : new FakeOidcUser(user, user) { Tenant = "a-tenant", TenantId = Guid.Parse(tenant) });

    public static string AuthorizeUrl(params (string Name, string? Value)[] changes)
    {
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "offline_access",
            ["code_challenge"] = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier))),
            ["code_challenge_method"] = "S256",
        };
        foreach (var (name, value) in changes)
            query[name] = value;
        return QueryHelpers.AddQueryString(
            AuthorizationServerDefaults.AuthorizationPath,
            query.Where(parameter => parameter.Value is not null));
    }

    // What the client reads from the address the browser is sent back to.
    public static Dictionary<string, string> AnswerIn(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(RedirectUri, response.Headers.Location!.AbsoluteUri, StringComparison.Ordinal);
        return QueryHelpers.ParseQuery(response.Headers.Location.Query)
            .ToDictionary(parameter => parameter.Key, parameter => parameter.Value.ToString());
    }

    // The error on the page of the app, for a request the client cannot be told about.
    public static string? ShownErrorIn(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var page = response.Headers.Location!.OriginalString.Split('?');
        Assert.EndsWith(AuthorizationServerDefaults.ConnectRefusedPath, page[0], StringComparison.Ordinal);
        return QueryHelpers.ParseQuery(page[1])["error"];
    }

    // The whole flow: sign in, connect, trade the code for tokens.
    public async Task<Tokens> ConnectAsync(
        string user,
        string? tenant = TestTenants.Acme,
        string clientId = ClientId,
        string scope = "offline_access")
    {
        using var browser = await SignInAsync(user, tenant);
        using var response = await browser.NavigateAsync(
            AuthorizeUrl(("client_id", clientId), ("scope", scope)));
        if (!IsAskingTheUser(response))
            return await TradeAsync(AnswerIn(response)["code"], clientId);

        using var allowed = await AnswerAsync(
            browser,
            response,
            new { groups = scope.Split(' ') });
        return await TradeAsync(AnswerIn(allowed)["code"], clientId);
    }

    public static bool IsAskingTheUser(HttpResponseMessage response) =>
        response.Headers.Location?.OriginalString.Contains("/account?", StringComparison.Ordinal) == true;

    // What the sign-in page shows after the redirect to it.
    public static async Task<JsonElement> QuestionInAsync(Browser browser, HttpResponseMessage response)
    {
        var (steps, query) = StepsOf(response);
        using var question = await browser.FetchAsync($"{steps}{query}");
        return await question.JsonAsync();
    }

    public static async Task<HttpResponseMessage> CompleteAsync(
        Browser browser,
        HttpResponseMessage response,
        string step,
        object input)
    {
        var (steps, query) = StepsOf(response);
        return await browser.SendJsonAsync(HttpMethod.Post, $"{steps}/steps/{step}{query}", input);
    }

    // Answers the consent step and goes where the page goes.
    public static async Task<HttpResponseMessage> AnswerAsync(
        Browser browser,
        HttpResponseMessage response,
        object answer)
    {
        using var done = await CompleteAsync(browser, response, "consent", answer);
        return await browser.NavigateAsync((await done.JsonAsync()).GetProperty("url").GetString()!);
    }

    private static (string Steps, string Query) StepsOf(HttpResponseMessage response)
    {
        var address = response.Headers.Location!.OriginalString;
        var at = address.IndexOf("/account?", StringComparison.Ordinal);
        Assert.True(at >= 0, address);
        return ($"{address[..at]}{BffDefaults.SignInStepsPath}", address[(at + "/account".Length)..]);
    }

    public async Task<Tokens> TradeAsync(string code, string clientId = ClientId)
    {
        using var response = await PostTokenAsync(
            ("grant_type", "authorization_code"),
            ("client_id", clientId),
            ("redirect_uri", RedirectUri),
            ("code", code),
            ("code_verifier", Verifier));
        return await TokensInAsync(response);
    }

    public Task<HttpResponseMessage> RefreshAsync(Tokens tokens, string clientId = ClientId) => PostTokenAsync(
        ("grant_type", "refresh_token"),
        ("client_id", clientId),
        ("refresh_token", tokens.RefreshToken));

    public static async Task<Tokens> TokensInAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.IsSuccessStatusCode, body);
        var json = JsonElement.Parse(body);
        return new Tokens(
            json.GetProperty("access_token").GetString()!,
            json.GetProperty("refresh_token").GetString()!,
            TimeSpan.FromSeconds(json.GetProperty("expires_in").GetInt32()));
    }

    public static async Task<string?> ErrorInAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("error").GetString();

    public async Task<HttpResponseMessage> CallAsync(Tokens tokens, string path = Me)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return await Client.SendAsync(request, Cancel);
    }

    public async Task<HttpStatusCode> StatusOfCallAsync(Tokens tokens, string path = Me)
    {
        using var response = await CallAsync(tokens, path);
        return response.StatusCode;
    }

    public async Task<MeResponse> WhoAmIAsync(Tokens tokens, string path = Me)
    {
        using var response = await CallAsync(tokens, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MeResponse>(Cancel))!;
    }

    public async Task<HttpStatusCode> StatusOfPostAsync(Tokens tokens, string path = Accounts)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        using var response = await Client.SendAsync(request, Cancel);
        return response.StatusCode;
    }

    // Connects once without permission groups, so the user exists, and gives the role.
    public async Task GiveRolesAsync(string user, params string[] roles)
    {
        var me = await WhoAmIAsync(await ConnectAsync(user));
        await App.Users.SetRolesAsync(AppUserId.Parse(me.UserId!, null), roles, Cancel);
    }

    public async Task SetEnabledAsync(string? userId, bool isEnabled)
    {
        var user = await App.Users.FindByIdAsync(AppUserId.Parse(userId!, null), Cancel);
        await App.Users.UpdateAsync(user! with { IsEnabled = isEnabled }, Cancel);
    }

    public async Task<HttpResponseMessage> PostAsync(string path, params (string Name, string Value)[] fields)
    {
        using var content = new FormUrlEncodedContent(fields.ToDictionary(field => field.Name, field => field.Value));
        return await Client.PostAsync(new Uri(path, UriKind.Relative), content, Cancel);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }

    private static MeResponse WhoAmI(
        ICurrentUser user,
        ICurrentOrigin origin,
        IOptions<PermissionOptions> permissions,
        HttpContext context) => new(
            user.UserId,
            context.RequestServices.GetService<ITenantContext>()?.TenantId?.ToString(),
            origin.Origin.Application,
            origin.Origin.Channel,
            [.. user.Principal.FindAll(permissions.Value.ClaimType).Select(claim => claim.Value)]);

    private Task<HttpResponseMessage> PostTokenAsync(params (string Name, string Value)[] fields) =>
        PostAsync(AuthorizationServerDefaults.TokenPath, fields);
}

internal sealed record Tokens(string AccessToken, string RefreshToken, TimeSpan ExpiresIn);

internal sealed record MeResponse(
    string? UserId,
    string? TenantId,
    string? Application,
    string? Channel,
    IReadOnlyList<string> Permissions
);
