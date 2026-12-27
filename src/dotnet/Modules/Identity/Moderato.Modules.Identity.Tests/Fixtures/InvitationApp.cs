using Moderato.Modules.Identity.Infrastructure.Database;
using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Contracts;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Identity.AccountMail;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Identity.Tests;

// The provider signs people in, the app lets in only who is invited. The mail goes through the real queue.
internal sealed class InvitationApp(
    IdentityApp app,
    OpenedMail mail,
    LogLines log
) : IAsyncDisposable
{
    private const string Invitations = "/api/moderato/identity/invitations";

    private static readonly Dictionary<string, string[]> ProviderRoles = new()
    {
        ["auditor"] = ["auditor"],
        ["inviter"] = ["inviter"],
    };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public IdentityApp App => app;

    public LogLines Log => log;

    public static async Task<InvitationApp> StartAsync(
        string connectionString,
        InvitationAcceptance acceptedBy = InvitationAcceptance.OnlyInvitedAddress,
        bool hasProviderRoles = false,
        Action<IdentityModuleBuilder>? configure = null,
        IReadOnlyDictionary<string, string?>? settings = null)
    {
        var mail = new OpenedMail();
        var log = new LogLines();
        var all = new Dictionary<string, string?>
        {
            [$"Moderato:Identity:Schemes:{BffDefaults.OpenIdConnectScheme}:SignIn"] = "InviteOnly",
            ["Moderato:Mail:AppName"] = "Test",
            ["Moderato:Mail:AppUrl"] = "https://app.test",
            ["Moderato:Mail:System:Address"] = "noreply@app.test",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            all[key] = value;
        var app = await IdentityApp.StartAsync(
            identity =>
            {
                identity.AddRole("admin", RoleLevels.Tenant, [.. IdentityPermissions.All, IdentityApp.ReadAccounts])
                    .AddRole("inviter", RoleLevels.Tenant, IdentityPermissions.UsersInvite)
                    .AddRole("auditor", RoleLevels.Tenant | RoleLevels.Unit, IdentityApp.ReadAccounts)
                    .AddRole("teller", RoleLevels.Tenant)
                    .AddRole(
                        "unit-admin",
                        RoleLevels.Unit,
                        IdentityPermissions.UsersInvite,
                        IdentityPermissions.RoleAssignmentsAssign,
                        IdentityApp.ReadAccounts);
                if (hasProviderRoles)
                    identity.UseProviderManagedUsers(ProviderRoles);
            },
            all,
            store: builder =>
            {
                builder.Logging.ClearProviders().SetMinimumLevel(LogLevel.Trace).AddProvider(log);
                builder.AddMessagingWithoutRelay();
                builder.Services.AddModeratoETags();
                builder.Services.AddModeratoUnits();
                builder.Services.AddSingleton<IUnitTree, DistrictAndBranch>();
                builder.Services.AddModeratoMail(builder.Configuration);
                builder.AddIdentityModule(module =>
                {
                    module.UseSqlServer(connectionString)
                        .UseUsersPerTenant()
                        .AddAccountMails()
                        .AddInvitations(acceptedBy);
                    if (hasProviderRoles)
                        module.ManageUsers();
                    else
                        module.ManageRoles(roles => roles.UseTenantAdminRole("admin"));
                    configure?.Invoke(module);
                });
                builder.Services.AddSingleton<IMailVault>(mail);
                builder.Services.AddSingleton<IMailTransport, NoTransport>();
            },
            map: web => web.MapGroup("").RequireBffCsrfHeader().MapModules());
        return new InvitationApp(app, mail, log);
    }

    public async Task<Browser> SignInAsAsync(string tenant, params string[] roles)
    {
        var subject = Guid.NewGuid().ToString("N");
        await using (var scope = InTenant(tenant))
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<IAppUserStore>().CreateAsync(
                new AppUser(AppUserId.New(app.Time), "Grace") { Roles = roles },
                new UserLoginInfo(IdentityApp.OidcLoginProvider(app), subject, null),
                Cancel));
        }

        return await app.SignedInBrowserAsync(new FakeOidcUser(subject, "Grace")
        {
            TenantId = Guid.Parse(tenant),
            Roles = roles,
        });
    }

    public async Task GiveOnUnitAsync(string tenant, Browser browser, string role, Guid unit)
    {
        await using var scope = InTenant(tenant);
        var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();
        db.AppUserRoles.Add(new AppUserRoleRow { UserId = await IdOfAsync(browser), Role = role, UnitId = unit });
        await db.SaveChangesAsync(Cancel);
    }

    public static Task<HttpResponseMessage> TryInviteAsync(
        Browser admin,
        string email,
        string[] roles,
        Guid? unitId = null) =>
        admin.SendJsonAsync(HttpMethod.Post, Invitations, new { email, roles, unitId });

    // The token of the link in the mail.
    public async Task<string> InviteAsync(Browser admin, string email, string[] roles, Guid? unitId = null)
    {
        using var invited = await TryInviteAsync(admin, email, roles, unitId);
        await invited.AssertStatusAsync(HttpStatusCode.NoContent);
        return TokenOf(email);
    }

    public string TokenOf(string email) => LinkTo(email).Fragment[1..];

    public Uri LinkTo(string email) => new(ModelOf(email).GetProperty("Link").GetString()!);

    public JsonElement ModelOf(string email) => MailsTo(email).Last();

    public IEnumerable<JsonElement> MailsTo(string email) => mail.Models
        .Where(model => model.Address == email)
        .Select(model => model.Model);

    public static async Task<IReadOnlyList<InvitationItem>> ListAsync(Browser admin)
    {
        using var response = await admin.FetchAsync($"{Invitations}?pageSize=100");
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResult<InvitationItem>>(Cancel))!.Items;
    }

    public static async Task<InvitationItem> FindAsync(Browser admin, string email) =>
        Assert.Single(await ListAsync(admin), item => item.Email == email);

    public static Task<HttpResponseMessage> SendAgainAsync(Browser admin, Guid id) =>
        admin.SendJsonAsync(HttpMethod.Post, $"{Invitations}/{id}/send-again");

    public static Task<HttpResponseMessage> WithdrawAsync(Browser admin, Guid id) =>
        admin.SendJsonAsync(HttpMethod.Delete, $"{Invitations}/{id}");

    public static Task<HttpResponseMessage> OpenAsync(Browser browser, string token) =>
        browser.SendJsonAsync(HttpMethod.Post, "/api/moderato/identity/account/invitation", new { token });

    // Opens the link and goes to the provider; the answer to its callback is still to come.
    public async Task<FakeOidcAuthorization> StartAcceptingAsync(Browser browser, string token, FakeOidcUser person)
    {
        using var opened = await OpenAsync(browser, token);
        await opened.AssertStatusAsync(HttpStatusCode.OK);
        var page = (await opened.Content.ReadFromJsonAsync<OpenInvitationResponse>(Cancel))!;
        using var login = await browser.NavigateAsync(page.SignInPath!);
        return app.IdentityProvider.Authorize(login.Headers.Location!, person);
    }

    // Where the sign-in through the link ends.
    public async Task<string?> AcceptAsync(Browser browser, string token, FakeOidcUser person)
    {
        var answer = await StartAcceptingAsync(browser, token, person);
        return await FinishAcceptingAsync(browser, answer);
    }

    public static async Task<string?> FinishAcceptingAsync(Browser browser, FakeOidcAuthorization answer)
    {
        using var callback = await browser.PostFormAsync(answer.RedirectUri, answer.Fields, isCrossSite: true);
        return callback.Headers.Location?.ToString();
    }

    public static FakeOidcUser Person(string email, bool isVerified = true) =>
        new(Guid.NewGuid().ToString("N"), "Ada") { Email = email, IsEmailVerified = isVerified };

    public static async Task<Guid> IdOfAsync(Browser browser)
    {
        using var response = await browser.FetchAsync("/me");
        return Guid.Parse((await response.Content.ReadFromJsonAsync<IdentityApp.MeResponse>(Cancel))!.UserId!);
    }

    // As role, or role@unit.
    public async Task<string[]> RolesOfAsync(string tenant, Guid user)
    {
        await using var scope = InTenant(tenant);
        return await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().AppUserRoles
            .Where(row => row.UserId == user)
            .OrderBy(row => row.Role)
            .Select(row => row.UnitId == null ? row.Role : row.Role + "@unit")
            .ToArrayAsync(Cancel);
    }

    public async Task<int> UsersWithEmailAsync(string email)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Users
            .IgnoreQueryFilters()
            .CountAsync(user => user.Email == email, Cancel);
    }

    public async Task<IReadOnlyList<string>> OutboxAsync(string? type = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var bodies = await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database
            .SqlQuery<byte[]>(
                $"SELECT Body AS [Value] FROM [identity].OutboxMessages WHERE {type} IS NULL OR Type = {type}")
            .ToListAsync(Cancel);
        return [.. bodies.Select(Encoding.UTF8.GetString)];
    }

    public AsyncServiceScope InTenant(string tenant)
    {
        var scope = app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        return scope;
    }

    public async ValueTask DisposeAsync()
    {
        await app.DisposeAsync();
        log.Dispose();
    }
}

// What goes into the sealed queue, readable for the test only.
internal sealed class OpenedMail : IMailVault
{
    private readonly ConcurrentQueue<string> _plain = new();

    public IEnumerable<(string Address, JsonElement Model)> Models => _plain
        .Select(plain => JsonElement.Parse(plain))
        .Select(mail => (
            Property(Property(mail, "recipient"), "address").GetString()!,
            JsonElement.Parse(Property(mail, "model").GetString()!)));

    public string Protect(string plain)
    {
        _plain.Enqueue(plain);
        return $"sealed-{_plain.Count}";
    }

    public string Unprotect(string protectedText) => throw new NotSupportedException();

    private static JsonElement Property(JsonElement parent, string name) => parent.EnumerateObject()
        .Single(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
}

internal sealed class NoTransport : IMailTransport
{
    public string Provider => "none";

    public bool IsDevCatcher => true;

    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class LogLines : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IReadOnlyCollection<string> All => _lines;

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) => _lines.Enqueue(formatter(state, exception) + exception);

    public void Dispose()
    {
    }
}
