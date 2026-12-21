using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>
/// The <c>local</c> sign-in scheme (ADR-0036): ASP.NET Core Identity accounts, challenged once at
/// <c>/bff/login?scheme=local</c>
/// (the BFF's sign-in form), the account ends in the BFF cookie (sub = Identity user id). Identity runs on an in-memory
/// store.
/// </summary>
public sealed partial class SigningInWithLocalAccounts
{
    private const string UserName = "alice@contoso.test";
    private const string Password = "Correct-horse-1";
    private const string WrongPassword = "Not-the-password-9";

    [Fact]
    public async Task Login_with_the_local_scheme_redirects_to_the_sign_in_form_with_the_return_path()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync("/bff/login?scheme=local&returnUrl=%2Faccounts");

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal("/bff/login/local?returnUrl=%2Faccounts", login.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_sign_in_form_carries_an_antiforgery_token_and_may_not_be_framed()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var form = await browser.NavigateAsync(BffDefaults.LocalSignInPath);

        Assert.Equal(HttpStatusCode.OK, form.StatusCode);
        Assert.Equal("text/html", form.Content.Headers.ContentType!.MediaType);
        Assert.Matches(TokenPattern(), await form.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Contains(
            "frame-ancestors 'none'",
            Assert.Single(form.Headers.GetValues("Content-Security-Policy")),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_right_password_signs_into_the_session_cookie_and_returns_to_the_local_path()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var signIn = await SignInAsync(browser, UserName, Password, "/accounts");

        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        Assert.Equal("/accounts", signIn.Headers.Location!.OriginalString);
        Assert.Contains(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task The_session_has_the_Identity_user_id_as_subject_and_the_user_name()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        using var signIn = await SignInAsync(browser, UserName, Password);

        using var user = await browser.FetchAsync(BffDefaults.UserPath);

        using var json = JsonDocument.Parse(
            await user.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(await AliceIdAsync(app), json.RootElement.GetProperty("sub").GetString());
        Assert.Equal(UserName, json.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Role_claims_of_the_account_grant_the_permissions_of_the_role_mapping()
    {
        await using var app = await StartAsync();
        var users = app.Services.GetRequiredService<UserManager<TestAccount>>();
        await users.AddClaimAsync((await users.FindByNameAsync(UserName))!, new Claim(ClaimTypes.Role, "auditor"));
        using var browser = app.CreateBrowser();
        using var signIn = await SignInAsync(browser, UserName, Password);

        using var user = await browser.FetchAsync(BffDefaults.UserPath);

        using var json = JsonDocument.Parse(
            await user.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            [BffApp.ReadAccounts],
            json.RootElement.GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()));
    }

    [Theory]
    [InlineData(UserName, WrongPassword)]
    [InlineData("nobody@contoso.test", Password)]
    public async Task A_wrong_password_or_an_unknown_user_returns_to_the_form_with_an_error_and_no_session(
        string userName,
        string password)
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var signIn = await SignInAsync(browser, userName, password, "/accounts");

        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        Assert.Equal(
            "/bff/login/local?error=sign-in-failed&returnUrl=%2Faccounts",
            signIn.Headers.Location!.OriginalString);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_out_as_Identity_does_by_default()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await SignInAsync(browser, UserName, WrongPassword);
        }

        using var signIn = await SignInAsync(browser, UserName, Password);

        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        Assert.StartsWith("/bff/login/local?error=", signIn.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
        var users = app.Services.GetRequiredService<UserManager<TestAccount>>();
        Assert.True(await users.IsLockedOutAsync((await users.FindByNameAsync(UserName))!));
    }

    [Fact]
    public async Task A_sign_in_post_without_the_antiforgery_token_is_refused()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var signIn = await browser.PostFormAsync(new Uri(Browser.Origin, BffDefaults.LocalSignInPath),
            new Dictionary<string, string> { ["userName"] = UserName, ["password"] = Password });

        await signIn.AssertProblemAsync(HttpStatusCode.BadRequest, BffProblemCodes.SignInFormInvalid);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task Sign_in_logs_carry_neither_the_user_name_nor_the_password()
    {
        var logs = new LogRecorder();
        await using var app = await StartAsync(
            builder => builder.Logging.AddProvider(logs).SetMinimumLevel(LogLevel.Trace));
        using var browser = app.CreateBrowser();

        using var wrong = await SignInAsync(browser, UserName, WrongPassword);
        using var right = await SignInAsync(browser, UserName, Password);

        Assert.Contains(logs.Messages, message => message.StartsWith("Local sign-in failed", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Messages, message => message.Contains("alice", StringComparison.OrdinalIgnoreCase)
            || message.Contains(WrongPassword, StringComparison.Ordinal) || message.Contains(
                Password,
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_unknown_user_still_goes_through_the_password_hasher_so_timing_does_not_reveal_accounts()
    {
        var hasher = new CountingPasswordHasher();
        await using var app = await StartAsync(
            builder => builder.Services.AddSingleton<IPasswordHasher<TestAccount>>(hasher));
        using var browser = app.CreateBrowser();
        var before = hasher.Verifications;

        using var signIn = await SignInAsync(browser, "nobody@contoso.test", Password);

        Assert.Equal(before + 1, hasher.Verifications);
    }

    [Fact]
    public async Task An_account_with_two_factor_enabled_is_refused_with_the_generic_error_and_the_reason_in_the_log()
    {
        var logs = new LogRecorder();
        await using var app = await StartAsync(
            builder => builder.Logging.AddProvider(logs).SetMinimumLevel(LogLevel.Trace));
        var users = app.Services.GetRequiredService<UserManager<TestAccount>>();
        await users.SetTwoFactorEnabledAsync((await users.FindByNameAsync(UserName))!, true);
        using var browser = app.CreateBrowser();

        using var signIn = await SignInAsync(browser, UserName, Password, "/accounts");

        Assert.Equal(
            "/bff/login/local?error=sign-in-failed&returnUrl=%2Faccounts",
            signIn.Headers.Location!.OriginalString);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
        Assert.Contains(logs.Messages, message => message.Contains("two-factor-unsupported", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("//evil.test")]
    [InlineData("/\\evil.test")]
    public async Task A_return_url_to_another_site_goes_to_the_root(string foreignPath)
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var form = await browser.NavigateAsync(
            BffDefaults.LocalSignInPath + "?foreignPath=" + Uri.EscapeDataString(foreignPath));
        using var signIn = await SignInAsync(browser, UserName, Password, foreignPath);

        Assert.Contains(
            "name=\"returnUrl\" value=\"/\"",
            await form.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
        Assert.Equal("/", signIn.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_session_cookie_carries_the_BFF_claim_set_and_no_Identity_claims()
    {
        await using var app = await StartAsync();
        var users = app.Services.GetRequiredService<UserManager<TestAccount>>();
        await users.AddClaimAsync((await users.FindByNameAsync(UserName))!, new Claim(ClaimTypes.Role, "auditor"));
        using var browser = app.CreateBrowser();
        using var signIn = await SignInAsync(browser, UserName, Password);

        var ticket = await app.StoredTicketAsync(browser);

        Assert.Equal(
            [BffDefaults.SignInSchemeClaimType, BffDefaults.SessionIdClaimType, "email", "name", "permission", "sub"],
            ticket.Principal.Claims.Select(claim => claim.Type).Distinct(StringComparer.Ordinal).Order(
                StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_eleventh_sign_in_post_within_a_minute_is_rate_limited()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var allowed = await SignInAsync(browser, "nobody@contoso.test", WrongPassword);
            Assert.Equal(HttpStatusCode.Redirect, allowed.StatusCode);
        }

        using var limited = await SignInAsync(browser, UserName, Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.DoesNotContain(browser.Cookies, cookie => cookie.Name == "__Host-bff");
    }

    [Fact]
    public async Task The_schemes_list_names_the_local_scheme()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var schemes = await browser.FetchAsync(BffDefaults.SchemesPath);

        using var json = JsonDocument.Parse(
            await schemes.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Contains(
            BffDefaults.LocalScheme,
            json.RootElement.GetProperty("schemes").EnumerateArray().Select(
                scheme => scheme.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Without_the_local_scheme_there_is_no_sign_in_form()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var form = await browser.NavigateAsync(BffDefaults.LocalSignInPath);

        Assert.Equal(HttpStatusCode.NotFound, form.StatusCode);
    }

    private static async Task<BffApp> StartAsync(Action<WebApplicationBuilder>? arrange = null)
    {
        var app = await BffApp.StartAsync(arrange: builder =>
        {
            builder.Services.AddSingleton<IUserStore<TestAccount>, InMemoryUserStore>();
            builder.Services.AddIdentityCore<TestAccount>().AddSignInManager();
            builder.AddModeratoBffLocalSignIn<TestAccount>();
            arrange?.Invoke(builder);
        });
        var users = app.Services.GetRequiredService<UserManager<TestAccount>>();
        var result = await users.CreateAsync(new TestAccount { UserName = UserName, Email = UserName }, Password);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(error => error.Code)));
        return app;
    }

    private static async Task<string> AliceIdAsync(BffApp app) =>
        (await app.Services.GetRequiredService<UserManager<TestAccount>>().FindByNameAsync(UserName))!.Id;

    /// <summary>
    /// The form as a browser fills it in: its antiforgery token (and cookie), the user name, the password, the return
    /// path.
    /// </summary>
    private static async Task<HttpResponseMessage> SignInAsync(
        Browser browser,
        string userName,
        string password,
        string returnUrl = "/")
    {
        using var form = await browser.NavigateAsync(
            BffDefaults.LocalSignInPath + "?returnUrl=" + Uri.EscapeDataString(returnUrl));
        var token = TokenPattern().Match(
            await form.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Groups[1].Value;
        return await browser.PostFormAsync(new Uri(
            Browser.Origin,
            BffDefaults.LocalSignInPath), new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["userName"] = userName,
                ["password"] = password,
                ["returnUrl"] = returnUrl,
            });
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    private sealed class CountingPasswordHasher : IPasswordHasher<TestAccount>
    {
        private readonly PasswordHasher<TestAccount> _inner = new();
        private int _verifications;

        public int Verifications => Volatile.Read(ref _verifications);

        public string HashPassword(TestAccount user, string password) => _inner.HashPassword(user, password);

        public PasswordVerificationResult VerifyHashedPassword(
            TestAccount user,
            string hashedPassword,
            string providedPassword)
        {
            Interlocked.Increment(ref _verifications);
            return _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }

    private sealed class LogRecorder : ILoggerProvider
    {
        private readonly List<string> _messages = [];

        public string[] Messages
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
            List<string> messages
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
                var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                    ? string.Join(" ", pairs.Select(pair => $"{pair.Key}={pair.Value}"))
                    : "";
                lock (messages)
                    messages.Add($"{formatter(state, exception)} {values}");
            }
        }
    }
}
