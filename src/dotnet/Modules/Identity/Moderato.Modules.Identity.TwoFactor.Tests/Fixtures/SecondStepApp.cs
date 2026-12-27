using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.Migrations;
using Moderato.Modules.Identity.TwoFactor;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Modules.Identity.Tests;

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class SecondStepDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        IdentityMigrations.MigrateUp(connectionString, hasUsersPerTenant: false);
        return Task.CompletedTask;
    }
}

// Local accounts; the mail and the messages to a phone are recorded instead of sent.
internal sealed class SecondStepApp(
    WebApplication app,
    FakeTimeProvider time,
    RecordedMail mails,
    RecordedPhone phone,
    Logs logs
) : IAsyncDisposable
{
    public const string Password = "Correct-horse-1";
    public const string TwoFactor = "/api/moderato/identity/account/two-factor";
    public const string Users = "/api/moderato/identity/users";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public FakeTimeProvider Time => time;

    public RecordedMail Mails => mails;

    public RecordedPhone Phone => phone;

    public Logs Logs => logs;

    public static async Task<SecondStepApp> StartAsync(
        string connectionString,
        Action<IdentityModuleBuilder> configure,
        Action<SignInRequirementsBuilder>? requirements = null)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var recorded = new RecordedMail(time);
        var phone = new RecordedPhone();
        var logs = new Logs();
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.AddProvider(logs);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Moderato:Bff:RolePermissions:admin:0"] = IdentityPermissions.UsersResetTwoFactor,
            ["Moderato:Bff:RolePermissions:admin:1"] = IdentityPermissions.UsersRead,
            ["Moderato:Bff:RolePermissions:reader:0"] = IdentityPermissions.UsersRead,
            ["Moderato:Mail:AppName"] = "Test",
            ["Moderato:Mail:AppUrl"] = "https://app.test",
            ["Moderato:Mail:System:Address"] = "noreply@app.test",
        });
        builder.Configuration.AddTestPepper();
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddKeyedSingleton<IDistributedCache>(BffDefaults.SessionStoreKey, new FakeTimeCache(time));
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoCurrentUser();
        builder.AddModeratoBff();
        builder.AddModeratoSignInRequirements(requirements ?? (_ => { }));
        builder.AddModeratoMessaging(
            messaging => messaging.UseInProcess().ConfigureRelay(relay => relay.IsEnabled = false));
        builder.Services.AddModeratoMail(builder.Configuration);
        builder.Services.AddSingleton(phone);
        builder.AddIdentityModule(identity =>
        {
            identity.UseSqlServerConnectionString("Default").AddAccountPage().ManageUsers();
            configure(identity);
        });
        builder.AddModeratoBffLocalSignIn<IdentityModuleUser>();
        builder.Services.AddKeyedSingleton<IMail>(IdentityModule.ModuleName, recorded);
        builder.Services.AddSingleton<IMailTransport, NoTransport>();
        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.UseModeratoBff();
        app.UseModeratoCurrentUser();
        app.UseAuthorization();
        app.Services.GetRequiredService<ISignInPipeline>().UseAfterAuthorization(app);
        app.MapModeratoBff();
        app.MapGroup("").RequireBffCsrfHeader().MapModules();
        await app.StartAsync(Cancel);
        return new SecondStepApp(app, time, recorded, phone, logs);
    }

    // A new name every time: the tests of a class share the database.
    public async Task<IdentityModuleUser> AddUserAsync(string? role = null, string? phoneNumber = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var name = $"{Guid.NewGuid():N}@contoso.test";
        var user = new IdentityModuleUser(name)
        {
            DisplayName = "Ada",
            Email = name,
            PhoneNumber = phoneNumber,
            PhoneNumberConfirmed = phoneNumber is not null,
        };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        if (role is not null)
            Assert.True((await users.AddClaimAsync(user, new Claim(ClaimTypes.Role, role))).Succeeded);
        return user;
    }

    public async Task<IdentityModuleUser> ReadAsync(IdentityModuleUser user)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>()
            .FindByIdAsync(user.Id.ToString()))!;
    }

    // As the lockout time passing: Identity reads the real clock.
    public Task EndLockoutAsync(IdentityModuleUser user) => ChangeAsync(user, stored => stored.LockoutEnd = null);

    public async Task ChangeAsync(IdentityModuleUser user, Action<IdentityModuleUser> change)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var stored = (await users.FindByIdAsync(user.Id.ToString()))!;
        change(stored);
        Assert.True((await users.UpdateAsync(stored)).Succeeded);
    }

    public Browser Visitor() => new(app.GetTestServer(), time);

    public async Task<(Browser Browser, JsonElement State)> AfterPasswordAsync(IdentityModuleUser user)
    {
        var browser = Visitor();
        _ = await SignInAsync(browser, "identifier", new { userName = user.UserName, returnUrl = "/orders" });
        return (browser, await SignInAsync(browser, "password", new { password = Password }));
    }

    public async Task<Browser> SignedInAsync(IdentityModuleUser user)
    {
        var (browser, state) = await AfterPasswordAsync(user);
        Assert.Equal("done", state.GetProperty("step").GetString());
        return browser;
    }

    public static Task<HttpResponseMessage> PostSignInAsync(Browser browser, string path, object body) =>
        browser.SendJsonAsync(HttpMethod.Post, $"{BffDefaults.SignInStepsPath}/{path}", body);

    public static async Task<JsonElement> SignInAsync(Browser browser, string path, object body) =>
        await ReadAsync(await PostSignInAsync(browser, path, body));

    public static async Task<JsonElement> PostAsync(Browser browser, string path, object body) =>
        await ReadAsync(await browser.SendJsonAsync(HttpMethod.Post, path, body));

    // On the account page; gives the key of the authenticator app and the recovery codes.
    public async Task<(byte[] Key, IReadOnlyList<string> Codes)> SetUpAuthenticatorAsync(Browser browser)
    {
        var started = await PostAsync(
            browser,
            $"{TwoFactor}/authenticator/start",
            new { currentPassword = Password });
        var key = AuthenticatorApp.KeyOf(started.GetProperty("key").GetString()!);
        var set = await PostAsync(
            browser,
            $"{TwoFactor}/authenticator",
            new { setUpToken = started.GetProperty("setUpToken").GetString(), code = CodeNow(key) });
        time.Advance(TimeSpan.FromMinutes(1));   // the code of the set-up is used
        return (key, [.. set.GetProperty("recoveryCodes").EnumerateArray().Select(code => code.GetString()!)]);
    }

    public string CodeNow(byte[] key) => AuthenticatorApp.CodeAt(key, time.GetUtcNow());

    public async ValueTask DisposeAsync() => await app.DisposeAsync();

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using (response)
        {
            await response.AssertStatusAsync(HttpStatusCode.OK);
            return await response.JsonAsync();
        }
    }
}

internal static class AuthenticatorApp
{
    public static byte[] KeyOf(string base32)
    {
        const string characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(base32
            .Select(c => characters.IndexOf(c, StringComparison.Ordinal))
            .Select(value => Convert.ToString(value, 2).PadLeft(5, '0')));
        return [.. bits.Chunk(8).Where(part => part.Length == 8).Select(part => Convert.ToByte(new string(part), 2))];
    }

    public static string CodeAt(byte[] key, DateTimeOffset time) => Totp.CodeOf(key, Totp.StepOf(time));
}

internal sealed class RecordedMail(
    TimeProvider time
) : IMail,
    IMailStager
{
    public List<QueuedMail> Queued { get; } = [];

    public MailBuilder To(MailRecipient recipient) => new(this, time, null, recipient);

    public void Stage(QueuedMail mail, MailKind kind, Type templateType) => Queued.Add(mail);

    public string LastCode() => JsonElement.Parse(Queued.Last(mail => mail.Template == "identity.two-factor-reset-code")
        .Model).GetProperty("Code").GetString()!;
}

internal sealed class RecordedPhone
{
    public List<(string Number, string Code)> Sent { get; } = [];
}

internal sealed class TestPhone(
    RecordedPhone recorded
) : ITwoFactorPhone
{
    public Task SendAsync(IdentityModuleUser user, string code, CancellationToken cancellationToken)
    {
        recorded.Sent.Add((user.PhoneNumber!, code));
        return Task.CompletedTask;
    }
}

internal sealed class NoTransport : IMailTransport
{
    public string Provider => "none";

    public bool IsDevCatcher => true;

    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken) => Task.CompletedTask;
}
