using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.Tests;

namespace Moderato.Modules.Identity.AccountMail.Tests;

// Local accounts with the account mails; the mail the module queues is recorded instead of sent.
internal sealed class MailApp(
    WebApplication app,
    FakeTimeProvider time,
    RecordedMail mails
) : IAsyncDisposable
{
    public const string Password = "Correct-horse-1";

    private const string Account = "/api/moderato/identity/account";

    public IServiceProvider Services => app.Services;

    public RecordedMail Mails => mails;

    public static async Task<MailApp> StartAsync(
        string connectionString,
        bool hasAccountMails = true,
        bool hasRecordedMail = true,
        string? tenantPath = null,
        InvitationAcceptance? invitations = null)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var recorded = new RecordedMail(time);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Bff:Authority"] = "https://login.example.test",
            ["Moderato:Bff:ClientId"] = "app",
            ["ConnectionStrings:Default"] = connectionString,
            ["Moderato:Bff:RolePermissions:admin:0"] = IdentityPermissions.UsersInvite,
            ["Moderato:Bff:RolePermissions:admin:1"] = IdentityPermissions.RoleAssignmentsAssign,
            ["Moderato:Bff:RolePermissions:boss:0"] = IdentityPermissions.UsersDisable,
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
        builder.AddMessagingWithoutRelay();
        builder.Services.AddModeratoMail(builder.Configuration);
        builder.AddIdentityModule(identity =>
        {
            identity.UseSqlServerConnectionString("Default").AddAccountPage()
                .RefuseBreachedPasswords(breached => breached.UseCommonPasswords());
            if (hasAccountMails)
                identity.AddAccountMails();
            if (invitations is { } acceptedBy)
                identity.ManageUsers().AddInvitations(acceptedBy);
        });
        builder.AddModeratoBffLocalSignIn<IdentityModuleUser>();
        if (hasRecordedMail)
            builder.Services.AddKeyedSingleton<IMail>(IdentityModule.ModuleName, recorded);
        builder.Services.AddSingleton<IMailTransport, NoTransport>();
        var app = builder.Build();
        if (tenantPath is not null)
            app.UsePathBase(tenantPath);

        app.UseModeratoProblemDetails();
        app.UseRouting();
        app.UseAuthentication();
        app.UseModeratoBff();
        app.UseModeratoCurrentUser();
        app.UseAuthorization();
        app.MapModeratoBff();
        app.MapGroup("").RequireBffCsrfHeader().MapModules();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new MailApp(app, time, recorded);
    }

    // A second account on the address: what a sign-in with a provider leaves next to a local account.
    public async Task AddProviderAccountAsync(string email)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var user = new IdentityModuleUser("provider-" + email) { DisplayName = "Ada", Email = email };
        var created = await users.CreateAsync(user);
        Assert.True(created.Succeeded, string.Join(", ", created.Errors.Select(error => error.Code)));
        user.GetType().GetProperty(nameof(IdentityModuleUser.IsEmailFromProvider))!.SetValue(user, true);
        Assert.True((await users.UpdateAsync(user)).Succeeded);
    }

    public async Task<Guid> AddLocalAccountAsync(string userName, bool hasPassword = true, string? email = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var user = new IdentityModuleUser(userName) { DisplayName = "Ada", Email = email ?? userName };
        var created = hasPassword ? await users.CreateAsync(user, Password) : await users.CreateAsync(user);
        Assert.True(created.Succeeded, string.Join(", ", created.Errors.Select(error => error.Code)));
        return user.Id;
    }

    public async Task GiveRoleAsync(Guid user, string role)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var given = await users.AddClaimAsync(
            (await users.FindByIdAsync(user.ToString()))!,
            new Claim(ClaimTypes.Role, role));
        Assert.True(given.Succeeded);
    }

    public async Task<IReadOnlyList<string>> RolesOfAsync(string userName)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        return [.. (await users.GetClaimsAsync((await users.FindByNameAsync(userName))!))
            .Where(claim => claim.Type == ClaimTypes.Role)
            .Select(claim => claim.Value)];
    }

    public async Task<IdentityModuleUser?> FindByNameAsync(string userName)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>()
            .FindByNameAsync(userName);
    }

    public async Task<IdentityModuleUser> FindAsync(Guid id)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        return (await users.FindByIdAsync(id.ToString()))!;
    }

    public async Task<Browser> SignInAsync(string userName, string password = Password)
    {
        var browser = new Browser(app.GetTestServer(), time);
        using var identified = await browser.SendJsonAsync(
            HttpMethod.Post,
            $"{BffDefaults.SignInStepsPath}/identifier",
            new { userName, returnUrl = "/" });
        await identified.AssertStatusAsync(HttpStatusCode.OK);
        using var signedIn = await browser.SendJsonAsync(
            HttpMethod.Post,
            $"{BffDefaults.SignInStepsPath}/password",
            new { password });
        await signedIn.AssertStatusAsync(HttpStatusCode.OK);
        return browser;
    }

    public Browser Visitor() => new(app.GetTestServer(), time);

    public static Task<HttpResponseMessage> PostAsync(Browser browser, string path, object body, string address = "") =>
        browser.SendJsonAsync(HttpMethod.Post, address + Account + path, body);

    public async ValueTask DisposeAsync() => await app.DisposeAsync();
}

internal sealed class RecordedMail(
    TimeProvider time
) : IMail,
    IMailStager
{
    public List<QueuedMail> Queued { get; } = [];

    public MailBuilder To(MailRecipient recipient) => new(this, time, null, recipient);

    public void Stage(QueuedMail mail, MailKind kind, Type templateType) => Queued.Add(mail);

}

internal static class MailLink
{
    public static Uri Of(QueuedMail mail) =>
        new(JsonElement.Parse(mail.Model).GetProperty("Link").GetString()!);

    // The query of the link in the mail, as the page of the app gets it.
    public static Dictionary<string, string> QueryOf(QueuedMail mail) =>
        Of(mail).Query.TrimStart('?').Split('&')
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
}

internal sealed class NoTransport : IMailTransport
{
    public string Provider => "none";

    public bool IsDevCatcher => true;

    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken) => Task.CompletedTask;
}
