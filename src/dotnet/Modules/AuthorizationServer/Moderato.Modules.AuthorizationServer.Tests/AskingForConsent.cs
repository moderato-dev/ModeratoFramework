using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Settings;
using Moderato.Settings.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AskingForConsent(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private const string Reporting = "reporting";
    private const string BothGroups = "offline_access read open";

    private static readonly string[] ReadOnly = [ConnectApp.Read];
    private static readonly string[] Both = [ConnectApp.Read, ConnectApp.Open];

    private readonly AdminChoices _admin = new();
    private readonly RecordedEvents _events = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_user_reads_who_asks_for_what()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");
        using var response = await browser.NavigateAsync(Url());

        var state = await ConnectApp.QuestionInAsync(browser, response);

        Assert.Equal("consent", state.GetProperty("step").GetString());
        var data = state.GetProperty("data");
        var application = data.GetProperty("application");
        Assert.Equal("Reporting", application.GetProperty("name").GetString());
        Assert.Equal("127.0.0.1", application.GetProperty("redirectHost").GetString());
        Assert.True(application.GetProperty("isVerified").GetBoolean());
        Assert.Equal("alice", data.GetProperty("userName").GetString());
        Assert.Equal("Acme", data.GetProperty("tenant").GetString());
        Assert.Equal(Both, data.GetProperty("groups").EnumerateArray().Select(
            group => group.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task An_unknown_product_is_shown_as_not_verified_with_the_host_that_publishes_it()
    {
        using var documents = new ProductDocuments();
        await using var app = await StartAsync(services: documents.AddTo);
        using var browser = await app.SignInAsync("alice");
        using var response = await browser.NavigateAsync(Url(("client_id", ProductDocuments.Unknown)));

        var application = (await ConnectApp.QuestionInAsync(browser, response))
            .GetProperty("data").GetProperty("application");

        Assert.False(application.GetProperty("isVerified").GetBoolean());
        Assert.Equal(new Uri(ProductDocuments.Unknown).Host, application.GetProperty("publishedBy").GetString());
    }

    [Fact]
    public async Task A_group_the_user_unticks_is_not_in_the_token()
    {
        await using var app = await StartAsync();
        await app.GiveRolesAsync("alice", "teller");

        var tokens = await AllowAsync(app, "alice", ReadOnly);
        using var refreshed = await app.RefreshAsync(tokens, Reporting);

        Assert.Equal([IdentityApp.ReadAccounts], (await app.WhoAmIAsync(tokens)).Permissions);
        Assert.Equal(HttpStatusCode.Forbidden, await app.StatusOfPostAsync(tokens));
        Assert.Equal(
            [IdentityApp.ReadAccounts],
            (await app.WhoAmIAsync(await ConnectApp.TokensInAsync(refreshed))).Permissions);
    }

    [Fact]
    public async Task A_group_the_application_did_not_ask_for_is_never_given()
    {
        await using var app = await StartAsync();
        await app.GiveRolesAsync("alice", "teller");

        var tokens = await AllowAsync(app, "alice", Both, scope: "offline_access read");

        Assert.Equal([IdentityApp.ReadAccounts], (await app.WhoAmIAsync(tokens)).Permissions);
    }

    [Fact]
    public async Task A_user_who_refuses_sends_the_application_away()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");
        using var response = await browser.NavigateAsync(Url());

        using var refused = await ConnectApp.AnswerAsync(browser, response, new { isRefused = true });

        Assert.Equal(Errors.AccessDenied, ConnectApp.AnswerIn(refused)["error"]);
        Assert.Empty(_events.Recorded);
    }

    [Fact]
    public async Task Allowing_nothing_is_no_answer()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");
        using var response = await browser.NavigateAsync(Url());

        var answer = new { groups = Array.Empty<string>() };
        using var nothing = await ConnectApp.CompleteAsync(browser, response, "consent", answer);

        Assert.Equal(HttpStatusCode.BadRequest, nothing.StatusCode);
        Assert.Equal(
            AuthorizationServerProblemCodes.PermissionGroupRequired,
            (await nothing.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task An_answer_counts_once_for_the_same_request_of_the_same_user()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");
        using var other = await app.SignInAsync("bob");
        using var response = await browser.NavigateAsync(Url());

        var seenByOther = await ConnectApp.QuestionInAsync(other, response);
        using var byOther = await ConnectApp.CompleteAsync(other, response, "consent", new { groups = Both });
        using var done = await ConnectApp.CompleteAsync(browser, response, "consent", new { groups = ReadOnly });
        var url = (await done.JsonAsync()).GetProperty("url").GetString()!;
        using var changed = await browser.NavigateAsync(
            url.Replace("code_challenge_method", "state=x&code_challenge_method", StringComparison.Ordinal));
        using var ofOther = await other.NavigateAsync(url);
        using var first = await browser.NavigateAsync(url);
        using var again = await browser.NavigateAsync(url);

        Assert.Equal("identifier", seenByOther.GetProperty("step").GetString());
        Assert.Equal(HttpStatusCode.Conflict, byOther.StatusCode);
        Assert.True(ConnectApp.IsAskingTheUser(changed));
        Assert.True(ConnectApp.IsAskingTheUser(ofOther));
        Assert.Contains("code", ConnectApp.AnswerIn(first));
        Assert.True(ConnectApp.IsAskingTheUser(again));
    }

    [Fact]
    public async Task An_answer_needs_the_header_another_site_cannot_send()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");
        using var response = await browser.NavigateAsync(Url());
        var page = response.Headers.Location!.OriginalString;

        using var forged = await browser.FetchAsync(
            page.Replace("/account?", $"{BffDefaults.SignInStepsPath}/steps/consent?", StringComparison.Ordinal),
            HttpMethod.Post,
            hasCsrfHeader: false);

        Assert.False(forged.IsSuccessStatusCode);
        Assert.Equal("consent", (await ConnectApp.QuestionInAsync(browser, response)).GetProperty("step").GetString());
    }

    [Theory]
    [InlineData(ConsentMemory.AlwaysAsk, true)]
    [InlineData(ConsentMemory.RememberUntilChanged, false)]
    public async Task The_app_chooses_whether_the_user_is_asked_again(ConsentMemory memory, bool isAsked)
    {
        await using var app = await StartAsync(memory);
        await AllowAsync(app, "alice", Both);

        Assert.Equal(isAsked, await IsAskedAsync(app, "alice"));
        Assert.True(await IsAskedAsync(app, "bob"));
        Assert.True(await IsAskedAsync(app, "alice", tenant: TestTenants.Globex));
        Assert.True(await IsAskedAsync(app, "alice", Url(("prompt", "consent"))));
    }

    [Theory]
    [InlineData(ConsentMemory.AlwaysAsk)]
    [InlineData(ConsentMemory.RememberUntilChanged)]
    public async Task Asked_again_the_groups_start_as_the_user_chose_them_the_last_time(ConsentMemory memory)
    {
        await using var app = await StartAsync(memory);
        await AllowAsync(app, "alice", ReadOnly);

        Assert.Equal(
            [("read", true, false), ("open", false, false)],
            await GroupsAsync(app, "alice", ("prompt", "consent")));
        Assert.Equal(
            [("read", true, false), ("open", true, false)],
            await GroupsAsync(app, "bob", ("prompt", "consent")));
    }

    [Fact]
    public async Task A_group_the_application_did_not_ask_for_before_starts_ticked_and_is_marked_as_new()
    {
        await using var app = await StartAsync();
        await AllowAsync(app, "alice", ReadOnly, scope: "offline_access read");

        Assert.Equal([("read", true, false), ("open", true, true)], await GroupsAsync(app, "alice"));
    }

    [Fact]
    public async Task The_last_choice_is_not_a_consent()
    {
        await using var app = await StartAsync();
        var tokens = await AllowAsync(app, "alice", ReadOnly);
        var user = AppUserId.Parse((await app.WhoAmIAsync(tokens)).UserId!, null);

        // The app starts to remember: what was answered before does not count.
        await using var remembering = await StartAsync(ConsentMemory.RememberUntilChanged, users: app.App.Users);
        Assert.True(await IsAskedAsync(remembering, "alice"));

        await using var scope = app.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IUserConnections>().EndAsync(user, Reporting, Cancel);
        Assert.Equal([("read", true, false), ("open", true, false)], await GroupsAsync(app, "alice"));
    }

    [Fact]
    public async Task A_remembered_answer_gives_the_same_groups()
    {
        await using var app = await StartAsync(ConsentMemory.RememberUntilChanged);
        await app.GiveRolesAsync("alice", "teller");
        await AllowAsync(app, "alice", ReadOnly);

        var tokens = await app.ConnectAsync("alice", clientId: Reporting, scope: BothGroups);

        Assert.Equal([IdentityApp.ReadAccounts], (await app.WhoAmIAsync(tokens)).Permissions);
        Assert.False(await IsAskedAsync(app, "alice", Url(("scope", "offline_access open"))));
    }

    [Theory]
    [InlineData("name")]
    [InlineData("redirect address")]
    public async Task The_user_is_asked_again_when_the_application_changed(string change)
    {
        await using var app = await StartAsync(ConsentMemory.RememberUntilChanged);
        await AllowAsync(app, "alice", Both);

        await app.RegisterAsync(change == "name"
            ? Application with { DisplayName = "Something else" }
            : Application with { RedirectUris = [.. Application.RedirectUris, new Uri("https://other.example/cb")] });

        Assert.True(await IsAskedAsync(app, "alice"));
    }

    [Fact]
    public async Task The_user_is_asked_again_for_one_more_group_and_when_a_group_gives_more()
    {
        var users = new InMemoryAppUserStore();
        await using var app = await StartAsync(ConsentMemory.RememberUntilChanged, users: users);
        await AllowAsync(app, "alice", ReadOnly, scope: "offline_access read");
        Assert.False(await IsAskedAsync(app, "alice", Url(("scope", "offline_access read"))));

        await using var next = await StartAsync(
            ConsentMemory.RememberUntilChanged,
            users: users,
            server: server => server.AddPermissionGroup(ConnectApp.Read, IdentityApp.OpenAccounts));

        Assert.True(await IsAskedAsync(app, "alice"));
        Assert.True(await IsAskedAsync(next, "alice", Url(("scope", "offline_access read"))));
    }

    [Fact]
    public async Task A_tenant_can_only_be_stricter()
    {
        await using var app = await StartAsync(ConsentMemory.RememberUntilChanged);
        await AllowAsync(app, "alice", Both);

        _admin.SetKey(
            SettingLayer.Tenant,
            TestTenants.Acme,
            $"{ConsentSettings.Section}:{nameof(ConsentSettings.Memory)}",
            "\"AlwaysAsk\"");
        Assert.True(await IsAskedAsync(app, "alice"));

        _admin.SetKey(
            SettingLayer.Platform,
            ISettingValueSource.PlatformScope,
            $"{ConsentSettings.Section}:{nameof(ConsentSettings.Memory)}",
            "\"AlwaysAsk\"");
        _admin.SetKey(
            SettingLayer.Tenant,
            TestTenants.Acme,
            $"{ConsentSettings.Section}:{nameof(ConsentSettings.Memory)}",
            "\"RememberUntilChanged\"");
        Assert.True(await IsAskedAsync(app, "alice"));
    }

    [Fact]
    public async Task A_client_that_wants_no_page_hears_that_consent_is_needed()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");

        using var response = await browser.NavigateAsync(Url(("prompt", "none")));

        Assert.Equal(Errors.ConsentRequired, ConnectApp.AnswerIn(response)["error"]);
    }

    [Fact]
    public async Task Giving_and_withdrawing_access_are_security_events_and_the_user_is_asked_again()
    {
        await using var app = await StartAsync(ConsentMemory.RememberUntilChanged);
        var tokens = await AllowAsync(app, "alice", ReadOnly);
        var user = (await app.WhoAmIAsync(tokens)).UserId!;

        bool isEnded, isEndedAgain;
        await using (var scope = app.App.Services.CreateAsyncScope())
        {
            var connections = scope.ServiceProvider.GetRequiredService<IUserConnections>();
            isEnded = await connections.EndAsync(AppUserId.Parse(user, null), Reporting, Cancel);
            isEndedAgain = await connections.EndAsync(AppUserId.Parse(user, null), Reporting, Cancel);
        }

        Assert.Equal((true, false), (isEnded, isEndedAgain));
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
        Assert.True(await IsAskedAsync(app, "alice"));
        Assert.Equal(
            [
                (SecurityEventKeys.ConsentGiven, (string?)user, (Guid?)Guid.Parse(TestTenants.Acme)),
                (SecurityEventKeys.ConsentWithdrawn, user, null),
            ],
            _events.Recorded.Select(recorded => (recorded.Key, recorded.AccountUserId, recorded.TenantId)));
    }

    private static ApplicationRegistration Application { get; } = ConnectApp.Desktop with
    {
        ClientId = Reporting,
        DisplayName = "Reporting",
        IsTrusted = false,
    };

    private static string Url(params (string Name, string? Value)[] changes) =>
        ConnectApp.AuthorizeUrl([("client_id", Reporting), ("scope", BothGroups), .. changes]);

    private static async Task<bool> IsAskedAsync(
        ConnectApp app,
        string user,
        string? url = null,
        string tenant = TestTenants.Acme)
    {
        using var browser = await app.SignInAsync(user, tenant);
        using var response = await browser.NavigateAsync(url ?? Url());
        return ConnectApp.IsAskingTheUser(response);
    }

    // The groups on the page: name, ticked, new.
    private static async Task<IEnumerable<(string?, bool, bool)>> GroupsAsync(
        ConnectApp app,
        string user,
        params (string Name, string? Value)[] changes)
    {
        using var browser = await app.SignInAsync(user);
        using var response = await browser.NavigateAsync(Url(changes));
        return [.. (await ConnectApp.QuestionInAsync(browser, response)).GetProperty("data").GetProperty("groups")
            .EnumerateArray().Select(group => (
                group.GetProperty("name").GetString(),
                group.GetProperty("isSelected").GetBoolean(),
                group.GetProperty("isNew").GetBoolean()))];
    }

    private static async Task<Tokens> AllowAsync(
        ConnectApp app,
        string user,
        string[] groups,
        string scope = BothGroups)
    {
        using var browser = await app.SignInAsync(user);
        using var response = await browser.NavigateAsync(Url(("scope", scope)));
        using var allowed = await ConnectApp.AnswerAsync(browser, response, new { groups });
        return await app.TradeAsync(ConnectApp.AnswerIn(allowed)["code"], Reporting);
    }

    private async Task<ConnectApp> StartAsync(
        ConsentMemory memory = ConsentMemory.AlwaysAsk,
        IAppUserStore? users = null,
        Action<AuthorizationServerModuleBuilder>? server = null,
        Action<IServiceCollection>? services = null)
    {
        var app = await ConnectApp.StartAsync(
            database,
            users: users,
            server: module =>
            {
                module.UseConsentMemory(memory);
                server?.Invoke(module);
            },
            services: collection =>
            {
                collection.AddSingleton<ISettingValueSource>(_admin);
                collection.AddSingleton<ISecurityEventRecorder>(_events);
                services?.Invoke(collection);
            });
        await app.RegisterAsync(Application);
        return app;
    }

    private sealed class RecordedEvents : ISecurityEventRecorder
    {
        private readonly ConcurrentQueue<SecurityEvent> _recorded = new();

        // The sign-ins are the BFF's.
        public IEnumerable<SecurityEvent> Recorded => _recorded.Where(
            recorded => recorded.Key is SecurityEventKeys.ConsentGiven or SecurityEventKeys.ConsentWithdrawn);

        public Task RecordAsync(SecurityEvent securityEvent, CancellationToken cancellationToken)
        {
            _recorded.Enqueue(securityEvent);
            return Task.CompletedTask;
        }
    }
}
