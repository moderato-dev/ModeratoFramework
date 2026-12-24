using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Identity.Tests;

// Static roles: admin (everything), helper (manages roles, reads accounts only), teller and auditor. One unit.
internal sealed class RolesApp(
    IdentityApp app
) : IAsyncDisposable
{
    public static readonly Guid Unit = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47");

    private const string Roles = "/api/moderato/identity/roles";
    private const string Users = "/api/moderato/identity/users";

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
                .AddRole("operator", RoleLevels.App, IdentityApp.ReadAccounts),
            IdentityApp.OpenSignIn,
            store: builder =>
            {
                builder.AddMessagingWithoutRelay();
                builder.Services.AddModeratoETags();
                builder.AddIdentityModule(identity =>
                {
                    identity.UseSqlServer(connectionString).ManageRoles(managed =>
                    {
                        managed.UseUnits<OneUnit>();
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
                        access.Has(IdentityApp.ReadAccounts, unit),
                        access.HasOnAnyLevel(IdentityApp.ReadAccounts),
                        access.UnitsWith(IdentityApp.ReadAccounts)));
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

    public ValueTask DisposeAsync() => app.DisposeAsync();

    public sealed record Access(
        bool IsEverywhere,
        bool IsOnUnit,
        bool IsOnAnyLevel,
        IReadOnlyList<Guid> Units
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

        public async Task<string[]> UsersAsync(string? search = null, bool? isEnabled = null) =>
        [
            .. (await ReadAsync<PagedResult<UserListItem>>(new HttpMethod("QUERY"), Users, new { search, isEnabled }))
                .Items.Select(user => user.DisplayName),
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

public sealed class OneUnit : IRoleUnits
{
    public ValueTask<bool> ExistsAsync(Guid unitId, CancellationToken cancellationToken) =>
        ValueTask.FromResult(unitId == RolesApp.Unit);
}
