using System.Globalization;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Identity.Tests;

// Static roles: admin (everything), helper (manages roles, reads accounts only), teller and auditor. Units: a
// district with a branch below it.
internal sealed class RolesApp(
    IdentityApp app
) : IAsyncDisposable
{
    public static readonly Guid Unit = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47");

    public static readonly Guid Branch = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48");

    private const string Roles = "/api/moderato/identity/roles";
    private const string AtUnit = "atUnit";
    private const string Users = "/api/moderato/identity/users";
    private const string Units = "/api/moderato/identity/units";

    private static readonly string[] UnitAdminPermissions =
    [
        IdentityPermissions.UsersRead,
        IdentityPermissions.UsersDisable,
        IdentityPermissions.UsersEnable,
        IdentityPermissions.UsersEdit,
        IdentityPermissions.UsersSetOneTimePassword,
        IdentityPermissions.RoleAssignmentsRead,
        IdentityPermissions.RoleAssignmentsAssign,
        IdentityPermissions.RoleAssignmentsRemove,
        IdentityApp.ReadAccounts,
    ];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public IServiceProvider Services => app.Services;

    public FakeTimeProvider Time => app.Time;

    // The unit every request is behind the address of, as with UsePath<District>("/n/{district}").
    public Guid? Here
    {
        get => Services.GetRequiredService<UnitAddress>().Unit;
        set => Services.GetRequiredService<UnitAddress>().Unit = value;
    }

    public static async Task<RolesApp> StartAsync(
        string connectionString,
        bool hasTenants = true,
        bool hasOwnRoles = true,
        Action<ManagedRolesBuilder>? roles = null,
        Action<DbContextOptionsBuilder>? database = null,
        Action<IServiceCollection>? services = null,
        Action<ModeratoIdentityBuilder>? identity = null)
    {
        var level = hasTenants ? RoleLevels.Tenant : RoleLevels.App;
        return new RolesApp(await IdentityApp.StartAsync(
            all =>
            {
                identity?.Invoke(all);
                all
                    .AddRole(
                        "admin",
                        level,
                        [.. IdentityPermissions.All, IdentityApp.ReadAccounts, IdentityApp.OpenAccounts])
                    .AddRole("helper", level, [.. IdentityPermissions.All, IdentityApp.ReadAccounts])
                    .AddRole("teller", level)
                    .AddRole("auditor", level | RoleLevels.Unit)
                    .AddRole("unit-admin", RoleLevels.Unit, UnitAdminPermissions)
                    .AddRole("local-admin", RoleLevels.Unit | RoleLevels.ThisLevelOnly, UnitAdminPermissions)
                    .AddRole("tenant-only", level | RoleLevels.ThisLevelOnly, UnitAdminPermissions)
                    .AddRole("guest", RoleLevels.Unit | RoleLevels.ThisLevelOnly, IdentityApp.ReadAccounts)
                    .AddRole("operator", RoleLevels.App, IdentityApp.ReadAccounts);
            },
            IdentityApp.OpenSignIn,
            store: builder =>
            {
                builder.AddMessagingWithoutRelay();
                builder.Services.AddModeratoETags();
                builder.Services.AddModeratoUnits();
                builder.Services.AddSingleton<IUnitTree, DistrictAndBranch>();
                builder.Services.AddSingleton<UnitAddress>();
                builder.Services.AddSingleton<IStartupFilter>(
                    provider => provider.GetRequiredService<UnitAddress>());
                builder.AddIdentityModule(identity =>
                {
                    identity.UseSqlServer(connectionString).ManageRoles(managed =>
                    {
                        if (hasTenants)
                            managed.UseTenantAdminRole("admin");
                        if (hasOwnRoles)
                            managed.AllowOwnRoles(level | RoleLevels.Unit);
                        roles?.Invoke(managed);
                    });
                    if (hasTenants)
                        identity.UseUsersPerTenant();
                });
                builder.Services.AddHttpContextAccessor();
                builder.Services.AddScoped<IUnitContext>(provider => new QueryUnitContext(
                    provider.GetRequiredService<IHttpContextAccessor>()));
                services?.Invoke(builder.Services);
                if (database is not null)
                    builder.Services.ConfigureDbContext<PerTenantIdentityModuleDbContext>(database);
            },
            map: web =>
            {
                web.MapGroup("").RequireBffCsrfHeader().MapModules();
                web.MapGet("/access", async (IAccessResolver resolver, Guid unit) =>
                {
                    var access = await resolver.GetAsync(Cancel);
                    return TypedResults.Ok(new Access(
                        access.Has(IdentityApp.ReadAccounts),
                        access.Has(IdentityApp.ReadAccounts, UnitId.From(unit)),
                        access.HasOnAnyLevel(IdentityApp.ReadAccounts)));
                });
                web.MapGet("/visible", async (IUnitAccess units) =>
                {
                    var visible = await units.GetAsync(IdentityApp.ReadAccounts, Cancel);
                    return TypedResults.Ok(
                        new[] { Unit, Branch }.Where(unit => visible.Contains(UnitId.From(unit))).ToArray());
                });
            },
            isMultiTenant: hasTenants));
    }

    public async Task<RolesUser> SignInAsync(string subject, string? tenant = TestTenants.Acme, params string[] roles)
    {
        var user = new RolesUser(subject, tenant);
        await SignInAgainAsync(user);
        if (roles.Length == 0)
            return user;

        await using (var scope = InTenant(tenant))
        {
            await scope.ServiceProvider.GetRequiredService<IAppUserStore>().SetRolesAsync(
                AppUserId.From(user.Id),
                roles,
                Cancel);
        }

        await SignInAgainAsync(user);
        return user;
    }

    // Other roles end the session.
    public async Task SignInAgainAsync(RolesUser user)
    {
        var browser = await app.SignedInBrowserAsync(user.Tenant is null
            ? new FakeOidcUser(user.Subject, user.Subject)
            : new FakeOidcUser(user.Subject, user.Subject) { Tenant = "a-tenant", TenantId = Guid.Parse(user.Tenant) });
        using var response = await browser.FetchAsync("/me");
        var me = (await response.Content.ReadFromJsonAsync<IdentityApp.MeResponse>(Cancel))!;
        user.Use(browser, Guid.Parse(me.UserId!));
    }

    public AsyncServiceScope InTenant(string? tenant)
    {
        var scope = Services.CreateAsyncScope();
        if (tenant is not null)
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        return scope;
    }

    // As a call with an access token: the principal carries the limit of the application.
    public async Task<bool> HasOnUnitWithinAsync(Guid user, string limit)
    {
        await using var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TestTenants.Acme, null));
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(
            user.ToString(),
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ModeratoClaimTypes.PermissionLimit, limit)], "token")));
        var access = await scope.ServiceProvider.GetRequiredService<IAccessResolver>().GetAsync(Cancel);
        return access.Has(IdentityApp.ReadAccounts, UnitId.From(Unit));
    }

    public ValueTask DisposeAsync() => app.DisposeAsync();

    public sealed record Access(
        bool IsEverywhere,
        bool IsOnUnit,
        bool IsOnAnyLevel
    );

    public sealed class RolesUser(
        string subject,
        string? tenant
    ) : IDisposable
    {
        private Browser? _browser;

        public Guid Id { get; private set; }

        public string Subject => subject;

        public string? Tenant => tenant;

        private Browser Browser => _browser!;

        public void Use(Browser browser, Guid id)
        {
            Dispose();
            _browser = browser;
            Id = id;
        }

        public void Dispose() => _browser?.Dispose();

        public Task<RoleListResponse> ListAsync() => ReadAsync<RoleListResponse>(HttpMethod.Get, Roles);

        public Task<RoleResponse> GetAsync(string role) => ReadAsync<RoleResponse>(HttpMethod.Get, $"{Roles}/{role}");

        public Task<RoleResponse> CreateAsync(string name, params string[] permissions) =>
            ReadAsync<RoleResponse>(HttpMethod.Post, Roles, new { name, permissions }, HttpStatusCode.Created);

        public Task<HttpResponseMessage> TryCreateAsync(string name, params string[] permissions) =>
            Browser.SendJsonAsync(HttpMethod.Post, Roles, new { name, permissions });

        public Task<RoleResponse> CopyAsync(string role, string name) =>
            ReadAsync<RoleResponse>(HttpMethod.Post, $"{Roles}/{role}/copy", new { name }, HttpStatusCode.Created);

        public Task<HttpResponseMessage> TryCopyAsync(string role, string name) =>
            Browser.SendJsonAsync(HttpMethod.Post, $"{Roles}/{role}/copy", new { name });

        public Task<HttpResponseMessage> EditAsync(RoleResponse role, string name, params string[] permissions) =>
            Browser.SendJsonAsync(HttpMethod.Put, $"{Roles}/{role.Role}", new { name, permissions }, role.Version);

        public Task<HttpResponseMessage> DeleteAsync(string role) =>
            Browser.SendJsonAsync(HttpMethod.Delete, $"{Roles}/{role}");

        public Task<HttpResponseMessage> PostAsync(string role, string action, object? body = null) =>
            Browser.SendJsonAsync(HttpMethod.Post, $"{Roles}/{role}/{action}", body);

        public Task<HttpResponseMessage> MakeNotDefaultAsync(string role) =>
            Browser.SendJsonAsync(HttpMethod.Delete, $"{Roles}/{role}/default");

        public async Task<int> PreviewDefaultAsync(string role) =>
            (await ReadAsync<DefaultRolePreviewResponse>(HttpMethod.Get, $"{Roles}/{role}/default")).Users;

        public Task<HttpResponseMessage> AssignAsync(Guid user, string role, Guid? unit = null) =>
            Browser.SendJsonAsync(HttpMethod.Put, AssignmentUrl(user, role, unit));

        public Task<HttpResponseMessage> RemoveAsync(Guid user, string role, Guid? unit = null) =>
            Browser.SendJsonAsync(HttpMethod.Delete, AssignmentUrl(user, role, unit));

        public async Task<string[]> RolesOfAsync(Guid user) =>
        [
            .. (await ReadAsync<UserRolesResponse>(HttpMethod.Get, $"{Users}/{user}/roles")).Roles.Select(
                role => role.UnitId is null ? role.Name : $"{role.Name}@unit"),
        ];

        public Task<PagedResult<UnitMemberItem>> MembersAsync(Guid unit) =>
            ReadAsync<PagedResult<UnitMemberItem>>(HttpMethod.Get, $"{Units}/{unit}/members");

        public Task<HttpResponseMessage> TryMembersAsync(Guid unit) =>
            Browser.SendJsonAsync(HttpMethod.Get, $"{Units}/{unit}/members");

        public Task<Guid[]> VisibleUnitsAsync() => ReadAsync<Guid[]>(HttpMethod.Get, "/visible");

        public async Task<string[]> UsersAsync(string? search = null, bool? isEnabled = null) =>
        [
            .. (await ReadAsync<PagedResult<UserListItem>>(new HttpMethod("QUERY"), Users, new { search, isEnabled }))
                .Items.Select(user => user.DisplayName),
        ];

        public async Task<string[]> FindUsersAsync(object query) =>
        [
            .. (await ReadAsync<PagedResult<UserListItem>>(new HttpMethod("QUERY"), Users, query))
                .Items.Select(user => user.DisplayName),
        ];

        public Task<HttpResponseMessage> TryFindUsersAsync() =>
            Browser.SendJsonAsync(new HttpMethod("QUERY"), Users, new { });

        public Task<UserAccessResponse> UserAccessAsync() =>
            ReadAsync<UserAccessResponse>(HttpMethod.Get, $"{Users}/access");

        // As asked at the address of a unit (the test host puts the scope in the unit of the query).
        public Task<UserAccessResponse> UserAccessAtAsync(Guid unit) =>
            ReadAsync<UserAccessResponse>(HttpMethod.Get, $"{Users}/access?{AtUnit}={unit}");

        public async Task<(Guid UserId, string Code)[]> SwitchUsersAsync(string action, params Guid[] users) =>
        [
            .. (await ReadAsync<SwitchUsersResponse>(HttpMethod.Post, $"{Users}/{action}", new { appUserIds = users }))
                .Refused.Select(user => (user.AppUserId, user.Code)),
        ];

        public Task<HttpResponseMessage> SwitchUserAsync(Guid user, string action) =>
            Browser.SendJsonAsync(HttpMethod.Post, $"{Users}/{user}/{action}");

        public Task<PagedResult<UserSessionItem>> SessionsAsync(Guid user, string query = "") =>
            ReadAsync<PagedResult<UserSessionItem>>(HttpMethod.Get, $"{Users}/{user}/sessions{query}");

        public Task<UserResponse> UserAsync(Guid user) =>
            ReadAsync<UserResponse>(HttpMethod.Get, $"{Users}/{user}");

        public Task<HttpResponseMessage> TryUserAsync(Guid user, string path = "") =>
            Browser.SendJsonAsync(HttpMethod.Get, $"{Users}/{user}{path}");

        public Task<UserPermissionsResponse> PermissionsAsync(Guid user) =>
            ReadAsync<UserPermissionsResponse>(HttpMethod.Get, $"{Users}/{user}/permissions");

        public Task<AssignableUnitsResponse> UnitsForAsync(string role, string search = "") =>
            ReadAsync<AssignableUnitsResponse>(HttpMethod.Get, $"{Roles}/{role}/units?search={search}");

        public Task<HttpResponseMessage> EditUserAsync(Guid user, string displayName) =>
            Browser.SendJsonAsync(HttpMethod.Put, $"{Users}/{user}", new { displayName });

        public Task<HttpResponseMessage> SetOneTimePasswordAsync(Guid user) =>
            Browser.SendJsonAsync(HttpMethod.Post, $"{Users}/{user}/one-time-password");

        public Task<HttpResponseMessage> TrySessionsAsync(Guid user) =>
            Browser.SendJsonAsync(HttpMethod.Get, $"{Users}/{user}/sessions");

        public Task<HttpResponseMessage> EndSessionsAsync(Guid user, Guid? session = null) =>
            Browser.SendJsonAsync(
                HttpMethod.Delete,
                session is null ? $"{Users}/{user}/sessions" : $"{Users}/{user}/sessions/{session}");

        public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path) =>
            Browser.SendJsonAsync(method, path);

        public async Task<HttpStatusCode> MeAsync()
        {
            using var response = await Browser.FetchAsync("/me");
            return response.StatusCode;
        }

        public Task<Access> AccessAsync(Guid unit) => ReadAsync<Access>(HttpMethod.Get, $"/access?unit={unit}");

        public async Task<bool> MayOpenAccountsAsync()
        {
            using var response = await Browser.SendJsonAsync(HttpMethod.Post, "/accounts");
            return response.StatusCode == HttpStatusCode.NoContent;
        }

        private static string AssignmentUrl(Guid user, string role, Guid? unit) => string.Create(
            CultureInfo.InvariantCulture,
            $"{Users}/{user}/roles/{role}{(unit is null ? "" : $"?unitId={unit}")}");

        private async Task<T> ReadAsync<T>(
            HttpMethod method,
            string path,
            object? body = null,
            HttpStatusCode expected = HttpStatusCode.OK)
        {
            using var response = await Browser.SendJsonAsync(method, path, body);
            await response.AssertStatusAsync(expected);
            return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
        }
    }
}

// The unit of the address, for a test: `?atUnit=<id>` of the request.
internal sealed class QueryUnitContext(IHttpContextAccessor http) : IUnitContext
{
    public UnitPath? Path =>
        Guid.TryParse(http.HttpContext?.Request.Query["atUnit"], out var unit)
            ? unit == RolesApp.Branch
                ? UnitPath.Of<District>(UnitId.From(RolesApp.Unit)).Then<Branch>(UnitId.From(unit))
                : UnitPath.Of<District>(UnitId.From(unit))
            : null;
}

public sealed class District : Unit;

public sealed class Branch : Unit<District>;

public sealed class DistrictAndBranch : IUnitTree
{
    private static readonly UnitTree Tree = new(
    [
        new UnitNode(typeof(District), UnitId.From(RolesApp.Unit), ParentId: null) { Name = "North" },
        new UnitNode(typeof(Branch), UnitId.From(RolesApp.Branch), UnitId.From(RolesApp.Unit)) { Name = "Antwerp" },
    ]);

    public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Tree);

    public UnitTree GetNow() => Tree;

    public void Evict()
    {
    }
}

internal sealed class UnitAddress : IStartupFilter
{
    public Guid? Unit { get; set; }

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, call) =>
        {
            if (Unit is { } unit)
            {
                var tree = context.RequestServices.GetRequiredService<IUnitTree>().GetNow();
                context.RequestServices.GetRequiredService<UnitContextAccessor>().Set(
                    UnitPath.Find(tree, UnitId.From(unit))!);
            }

            await call(context);
        });
        next(app);
    };
}
