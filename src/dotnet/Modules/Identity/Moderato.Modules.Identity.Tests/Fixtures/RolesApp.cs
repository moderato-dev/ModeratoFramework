using System.Globalization;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
    private const string Users = "/api/moderato/identity/users";
    private const string Units = "/api/moderato/identity/units";

    private static readonly string[] UnitAdminPermissions =
    [
        IdentityPermissions.UsersRead,
        IdentityPermissions.UsersDisable,
        IdentityPermissions.UsersEnable,
        IdentityPermissions.RoleAssignmentsRead,
        IdentityPermissions.RoleAssignmentsAssign,
        IdentityPermissions.RoleAssignmentsRemove,
        IdentityApp.ReadAccounts,
    ];

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public IServiceProvider Services => app.Services;

    public static async Task<RolesApp> StartAsync(
        string connectionString,
        bool hasTenants = true,
        bool hasOwnRoles = true,
        Action<ManagedRolesBuilder>? roles = null,
        Action<DbContextOptionsBuilder>? database = null)
    {
        var level = hasTenants ? RoleLevels.Tenant : RoleLevels.App;
        return new RolesApp(await IdentityApp.StartAsync(
            identity => identity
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
                .AddRole("operator", RoleLevels.App, IdentityApp.ReadAccounts),
            IdentityApp.OpenSignIn,
            store: builder =>
            {
                builder.AddMessagingWithoutRelay();
                builder.Services.AddModeratoETags();
                builder.Services.AddModeratoUnits();
                builder.Services.AddSingleton<IUnitTree, DistrictAndBranch>();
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
        var browser = await app.SignedInBrowserAsync(tenant is null
            ? new FakeOidcUser(subject, subject)
            : new FakeOidcUser(subject, subject) { Tenant = "a-tenant", TenantId = Guid.Parse(tenant) });
        using var response = await browser.FetchAsync("/me");
        var me = (await response.Content.ReadFromJsonAsync<IdentityApp.MeResponse>(Cancel))!;
        var user = new RolesUser(browser, Guid.Parse(me.UserId!));
        if (roles.Length > 0)
        {
            await using var scope = Services.CreateAsyncScope();
            if (tenant is not null)
                scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
            await scope.ServiceProvider.GetRequiredService<IAppUserStore>().SetRolesAsync(
                AppUserId.From(user.Id),
                roles,
                Cancel);
        }

        return user;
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
        Browser browser,
        Guid id
    ) : IDisposable
    {
        public Guid Id { get; } = id;

        public void Dispose() => browser.Dispose();

        public Task<RoleListResponse> ListAsync() => ReadAsync<RoleListResponse>(HttpMethod.Get, Roles);

        public Task<RoleResponse> GetAsync(string role) => ReadAsync<RoleResponse>(HttpMethod.Get, $"{Roles}/{role}");

        public Task<RoleResponse> CreateAsync(string name, params string[] permissions) =>
            ReadAsync<RoleResponse>(HttpMethod.Post, Roles, new { name, permissions }, HttpStatusCode.Created);

        public Task<HttpResponseMessage> TryCreateAsync(string name, params string[] permissions) =>
            browser.SendJsonAsync(HttpMethod.Post, Roles, new { name, permissions });

        public Task<RoleResponse> CopyAsync(string role, string name) =>
            ReadAsync<RoleResponse>(HttpMethod.Post, $"{Roles}/{role}/copy", new { name }, HttpStatusCode.Created);

        public Task<HttpResponseMessage> TryCopyAsync(string role, string name) =>
            browser.SendJsonAsync(HttpMethod.Post, $"{Roles}/{role}/copy", new { name });

        public Task<HttpResponseMessage> EditAsync(RoleResponse role, string name, params string[] permissions) =>
            browser.SendJsonAsync(HttpMethod.Put, $"{Roles}/{role.Role}", new { name, permissions }, role.Version);

        public Task<HttpResponseMessage> DeleteAsync(string role) =>
            browser.SendJsonAsync(HttpMethod.Delete, $"{Roles}/{role}");

        public Task<HttpResponseMessage> PostAsync(string role, string action, object? body = null) =>
            browser.SendJsonAsync(HttpMethod.Post, $"{Roles}/{role}/{action}", body);

        public Task<HttpResponseMessage> MakeNotDefaultAsync(string role) =>
            browser.SendJsonAsync(HttpMethod.Delete, $"{Roles}/{role}/default");

        public async Task<int> PreviewDefaultAsync(string role) =>
            (await ReadAsync<DefaultRolePreviewResponse>(HttpMethod.Get, $"{Roles}/{role}/default")).Users;

        public Task<HttpResponseMessage> AssignAsync(Guid user, string role, Guid? unit = null) =>
            browser.SendJsonAsync(HttpMethod.Put, AssignmentUrl(user, role, unit));

        public Task<HttpResponseMessage> RemoveAsync(Guid user, string role, Guid? unit = null) =>
            browser.SendJsonAsync(HttpMethod.Delete, AssignmentUrl(user, role, unit));

        public async Task<string[]> RolesOfAsync(Guid user) =>
        [
            .. (await ReadAsync<UserRolesResponse>(HttpMethod.Get, $"{Users}/{user}/roles")).Roles.Select(
                role => role.UnitId is null ? role.Name : $"{role.Name}@unit"),
        ];

        public Task<PagedResult<UnitMemberItem>> MembersAsync(Guid unit) =>
            ReadAsync<PagedResult<UnitMemberItem>>(HttpMethod.Get, $"{Units}/{unit}/members");

        public Task<HttpResponseMessage> TryMembersAsync(Guid unit) =>
            browser.SendJsonAsync(HttpMethod.Get, $"{Units}/{unit}/members");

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
            browser.SendJsonAsync(new HttpMethod("QUERY"), Users, new { });

        public Task<UserAccessResponse> UserAccessAsync() =>
            ReadAsync<UserAccessResponse>(HttpMethod.Get, $"{Users}/access");

        public async Task<(Guid UserId, string Code)[]> SwitchUsersAsync(string action, params Guid[] users) =>
        [
            .. (await ReadAsync<SwitchUsersResponse>(HttpMethod.Post, $"{Users}/{action}", new { appUserIds = users }))
                .Refused.Select(user => (user.AppUserId, user.Code)),
        ];

        public Task<HttpResponseMessage> SwitchUserAsync(Guid user, string action) =>
            browser.SendJsonAsync(HttpMethod.Post, $"{Users}/{user}/{action}");

        public async Task<HttpStatusCode> MeAsync()
        {
            using var response = await browser.FetchAsync("/me");
            return response.StatusCode;
        }

        public Task<Access> AccessAsync(Guid unit) => ReadAsync<Access>(HttpMethod.Get, $"/access?unit={unit}");

        public async Task<bool> MayOpenAccountsAsync()
        {
            using var response = await browser.SendJsonAsync(HttpMethod.Post, "/accounts");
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
            using var response = await browser.SendJsonAsync(method, path, body);
            await response.AssertStatusAsync(expected);
            return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
        }
    }
}

public sealed class District : Unit;

public sealed class Branch : Unit<District>;

public sealed class DistrictAndBranch : IUnitTree
{
    private static readonly UnitTree Tree = new(
    [
        new UnitNode(typeof(District), UnitId.From(RolesApp.Unit), ParentId: null),
        new UnitNode(typeof(Branch), UnitId.From(RolesApp.Branch), UnitId.From(RolesApp.Unit)),
    ]);

    public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Tree);

    public UnitTree GetNow() => Tree;

    public void Evict()
    {
    }
}
