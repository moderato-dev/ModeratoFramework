using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.HttpSys;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Auditing.Abstractions;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// The <c>windows</c> sign-in scheme (ADR-0036): Negotiate is challenged once at <c>/bff/login?scheme=windows</c>, its
/// user ends in the BFF cookie (sub = SID). A stub handler stands in for Kerberos/NTLM under the Negotiate scheme.
/// </summary>
public sealed class SigningInWithWindows
{
    private const string AliceSid = "S-1-5-21-1004336348-1177238915-682003330-1001";
    private const string TellersGroupSid = "S-1-5-21-1004336348-1177238915-682003330-2001";
    private const string OtherGroupSid = "S-1-5-21-1004336348-1177238915-682003330-2002";

    [Fact]
    public async Task Login_with_the_windows_scheme_challenges_Negotiate()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync("/bff/login?scheme=windows");

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("Negotiate", Assert.Single(login.Headers.WwwAuthenticate).Scheme);
    }

    [Fact]
    public async Task The_Negotiate_answer_to_the_login_signs_into_the_session_cookie_and_returns_to_the_local_path()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows&returnUrl=%2Faccounts");

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/accounts", login.Headers.Location!.OriginalString);
        Assert.Contains(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task A_user_outside_the_requested_tenant_is_a_refused_sign_in_of_that_user()
    {
        var events = new RecordedSecurityEvents();
        await using var app = await StartAsync(events: events);
        using var browser = app.CreateBrowser();

        using var login = await NegotiateAsync(browser, $"/bff/login?scheme=windows&tenant={TestTenants.Globex}");

        Assert.Equal(BffDefaults.TenantNoAccessPath, login.Headers.Location!.OriginalString);
        var failed = Assert.Single(events.All);
        Assert.Equal(
            (SecurityEventKeys.SignInFailed, "windows", "other-tenant", Guid.Parse(TestTenants.Globex), AliceSid),
            (failed.Key, failed.Parameters["scheme"].Value, failed.Parameters["reason"].Value, failed.TenantId!.Value,
                failed.AccountUserId));
    }

    [Fact]
    public async Task The_session_has_the_SID_as_subject_and_the_account_name_without_Negotiate_on_later_requests()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");

        using var user = await browser.FetchAsync(BffDefaults.UserPath);

        Assert.Equal(HttpStatusCode.OK, user.StatusCode);
        using var json = JsonDocument.Parse(
            await user.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(AliceSid, json.RootElement.GetProperty("sub").GetString());
        Assert.Equal(@"CONTOSO\alice", json.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Windows_groups_grant_the_permissions_of_the_role_mapping()
    {
        await using var app = await StartAsync(
            new Dictionary<string, string?>
            {
                [$"Moderato:Bff:RolePermissions:{TellersGroupSid}:0"] = BffApp.ReadAccounts
            });
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");

        using var user = await browser.FetchAsync(BffDefaults.UserPath);

        using var json = JsonDocument.Parse(
            await user.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            [BffApp.ReadAccounts],
            json.RootElement.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    [Fact]
    public async Task The_session_cookie_holds_only_the_mapped_Windows_claims_even_when_no_Negotiate_event_runs()
    {
        await using var app = await StartAsync(
            new Dictionary<string, string?>
            {
                [$"Moderato:Bff:RolePermissions:{TellersGroupSid}:0"] = BffApp.ReadAccounts
            });
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");

        using var claims = await browser.FetchAsync("/session-claims");

        Assert.NotNull(Assert.Single(browser.Cookies, cookie => cookie.Name == "__Host-bff").Expires);

        Assert.Equal(HttpStatusCode.OK, claims.StatusCode);
        using var json = JsonDocument.Parse(
            await claims.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            ["bff_role", "bff_scheme", "bff_sid", "name", "permission", "sub"],
            json.RootElement.EnumerateArray().Select(claim => claim.GetString()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_Windows_user_without_a_SID_ends_on_the_refused_page_without_a_session()
    {
        var logs = new WarningRecorder();
        await using var app = await BffApp.StartAsync(arrange: builder =>
        {
            builder.AddModeratoBffWindowsSignIn();
            builder.Services.Configure<AuthenticationOptions>(options =>
                options.Schemes.Single(
                    scheme => scheme.Name == BffDefaults.WindowsScheme).HandlerType = typeof(StubNegotiateHandler));
            builder.Logging.AddProvider(logs);
        });
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync(
            "/bff/login?scheme=windows",
            new AuthenticationHeaderValue("Negotiate", "bob"));

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal(BffDefaults.SignInRefusedPath, login.Headers.Location!.OriginalString);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
        var warning = Assert.Single(
            logs.Messages,
            message => message.EventId == 1 && message.Text.StartsWith(
                "Windows sign-in refused",
                StringComparison.Ordinal));
        Assert.DoesNotContain("bob", warning.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task IIS_and_HTTP_sys_do_not_authenticate_Windows_users_per_request()
    {
        await using var app = await StartAsync();

        Assert.False(app.Services.GetRequiredService<IOptions<IISServerOptions>>().Value.AutomaticAuthentication);
        Assert.False(app.Services.GetRequiredService<IOptions<IISOptions>>().Value.AutomaticAuthentication);
        Assert.False(
            app.Services.GetRequiredService<IOptions<HttpSysOptions>>().Value.Authentication.AutomaticAuthentication);
    }

    [Fact]
    public async Task The_schemes_list_windows_next_to_OpenID_Connect()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.FetchAsync(BffDefaults.SchemesPath);

        Assert.Equal([BffDefaults.OpenIdConnectScheme, BffDefaults.WindowsScheme], await SchemeNamesAsync(response));
    }

    [Fact]
    public async Task Without_an_authority_OpenID_Connect_is_off_and_windows_is_the_only_and_default_sign_in_scheme()
    {
        await using var app = await StartAsync(
            new Dictionary<string, string?> { ["Moderato:Bff:Authority"] = "", ["Moderato:Bff:ClientId"] = "" },
            "Production");
        using var browser = app.CreateBrowser();

        using var schemes = await browser.FetchAsync(BffDefaults.SchemesPath);
        using var login = await browser.NavigateAsync("/bff/login");
        using var oidc = await browser.NavigateAsync(
            $"/bff/login?scheme={Uri.EscapeDataString(BffDefaults.OpenIdConnectScheme)}");

        Assert.Equal([BffDefaults.WindowsScheme], await SchemeNamesAsync(schemes));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        await oidc.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.UnknownSignInScheme);
    }

    [Fact]
    public async Task Another_group_in_the_directory_changes_the_rights_of_the_open_session()
    {
        var directory = new FakeDirectory(new WindowsAccount(IsEnabled: true, [TellersGroupSid]));
        await using var app = await StartWithDirectoryAsync(directory);
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");

        directory.Account = new WindowsAccount(IsEnabled: true, [OtherGroupSid]);
        var before = await browser.PermissionsAsync();
        app.Time.Advance(TimeSpan.FromMinutes(15));

        Assert.Equal([BffApp.OpenAccounts, BffApp.ReadAccounts], before!.Order());
        Assert.Equal([BffApp.OpenAccounts], (await browser.PermissionsAsync())!);
        Assert.Equal((AliceSid, @"CONTOSO\alice"), Assert.Single(directory.Asked));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_account_that_is_disabled_or_gone_in_the_directory_loses_its_session(bool isGone)
    {
        var directory = new FakeDirectory(new WindowsAccount(IsEnabled: true, [TellersGroupSid]));
        await using var app = await StartWithDirectoryAsync(directory);
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");

        directory.Account = isGone ? null : new WindowsAccount(IsEnabled: false, [TellersGroupSid]);
        app.Time.Advance(TimeSpan.FromMinutes(15));

        Assert.Null(await browser.PermissionsAsync());
    }

    [Fact]
    public async Task A_directory_that_does_not_answer_ends_no_session()
    {
        var directory = new FakeDirectory(new WindowsAccount(IsEnabled: true, [TellersGroupSid]));
        await using var app = await StartWithDirectoryAsync(directory);
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");

        directory.IsDown = true;
        app.Time.Advance(TimeSpan.FromMinutes(15));

        Assert.Equal([BffApp.OpenAccounts, BffApp.ReadAccounts], (await browser.PermissionsAsync())!.Order());
    }

    [Fact]
    public async Task Logout_of_a_windows_session_signs_out_only_the_session_cookie()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var login = await NegotiateAsync(browser, "/bff/login?scheme=windows");
        using var user = await browser.FetchAsync(BffDefaults.UserPath);
        var logoutUrl = JsonElement.Parse(
            await user.Content.ReadAsStringAsync(
                TestContext.Current.CancellationToken)).GetProperty("logoutUrl").GetString()!;

        using var logout = await browser.NavigateAsync(logoutUrl + "&returnUrl=%2Fbye");

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal("/bye", logout.Headers.Location!.OriginalString);
        using var gone = await browser.FetchAsync(BffDefaults.UserPath);
        Assert.Equal(HttpStatusCode.Unauthorized, gone.StatusCode);
    }

    private static Task<BffApp> StartWithDirectoryAsync(FakeDirectory directory) => StartAsync(
        new Dictionary<string, string?>
        {
            [$"Moderato:Bff:RolePermissions:{TellersGroupSid}:0"] = BffApp.ReadAccounts,
            [$"Moderato:Bff:RolePermissions:{OtherGroupSid}:0"] = BffApp.OpenAccounts,
        },
        directory: directory);

    private static Task<BffApp> StartAsync(
        IReadOnlyDictionary<string, string?>? settings = null,
        string environmentName = "Testing",
        RecordedSecurityEvents? events = null,
        FakeDirectory? directory = null) =>
        BffApp.StartAsync(settings, environmentName: environmentName, arrange: builder =>
        {
            if (events is not null)
                builder.Services.AddSingleton<ISecurityEventRecorder>(events);
            if (directory is not null)
                builder.Services.AddSingleton<IWindowsDirectory>(directory);

            builder.AddModeratoBffWindowsSignIn();
            builder.Services.Configure<AuthenticationOptions>(options =>
                options.Schemes.Single(
                    scheme => scheme.Name == BffDefaults.WindowsScheme).HandlerType = typeof(StubNegotiateHandler));
        });

    /// <summary>The browser's answer to the Negotiate challenge: the same request with the stub's token.</summary>
    private static Task<HttpResponseMessage> NegotiateAsync(Browser browser, string path) =>
        browser.NavigateAsync(path, new AuthenticationHeaderValue("Negotiate", "alice"));

    private static async Task<string?[]> SchemeNamesAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return [
            .. json.RootElement.GetProperty("schemes").EnumerateArray().Select(
                scheme => scheme.GetProperty("name").GetString())
        ];
    }

    private sealed class FakeDirectory(
        WindowsAccount account
    ) : IWindowsDirectory
    {
        public WindowsAccount? Account { get; set; } = account;

        public bool IsDown { get; set; }

        public List<(string Sid, string AccountName)> Asked { get; } = [];

        public Task<WindowsAccount?> FindAsync(string sid, string accountName, CancellationToken ct)
        {
            Asked.Add((sid, accountName));
            return IsDown ? throw new InvalidOperationException("No domain controller.") : Task.FromResult(Account);
        }
    }

    private sealed class WarningRecorder : ILoggerProvider
    {
        private readonly List<(int EventId, string Text)> _messages = [];

        public (int EventId, string Text)[] Messages
        {
            get
            {
                lock (_messages)
                    return [.. _messages];
            }
        }

        public ILogger CreateLogger(string categoryName) => new Recorder(_messages);

        public void Dispose()
        {
        }

        private sealed class Recorder(
            List<(int EventId, string Text)> messages
        ) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (messages)
                    messages.Add((eventId.Id, formatter(state, exception)));
            }
        }
    }

    /// <summary>
    /// Negotiate without Kerberos: <c>Authorization: Negotiate alice</c> authenticates CONTOSO\alice (SID, one group,
    /// more claims), <c>Negotiate bob</c> a user without a SID; no header: the challenge. Raises no
    /// <see cref="NegotiateEvents"/>, as on IIS or HTTP.sys, where Negotiate hands the server's Windows user over as
    /// is.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by the authentication system.")]
    private sealed class StubNegotiateHandler(
        IOptionsMonitor<NegotiateOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<NegotiateOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!AuthenticationHeaderValue.TryParse(
                Request.Headers.Authorization,
                out var header) || header is not { Scheme: "Negotiate", Parameter: "alice" or "bob" })
                return Task.FromResult(AuthenticateResult.NoResult());

            Claim[] claims = header.Parameter == "alice"
                ? [
                    new(ClaimTypes.Name, @"CONTOSO\alice"),
                    new(ClaimTypes.PrimarySid, AliceSid),
                    new(ClaimTypes.GroupSid, TellersGroupSid),
                    new(ClaimTypes.GroupSid, OtherGroupSid),
                    new(ClaimTypes.Upn, "alice@contoso.example")]
                : [new(ClaimTypes.Name, @"CONTOSO\bob")];
            var identity = new ClaimsIdentity(claims, "Kerberos", ClaimTypes.Name, ClaimTypes.GroupSid);
            return Task.FromResult(
                AuthenticateResult.Success(
                    new AuthenticationTicket(
                        new ClaimsPrincipal(identity),
                        new AuthenticationProperties { IsPersistent = true },
                        Scheme.Name)));
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            Response.Headers.WWWAuthenticate = "Negotiate";
            return Task.CompletedTask;
        }
    }
}
