using System.Net;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Auditing.Abstractions;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AssigningRoles(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_role_on_a_unit_counts_there_and_not_elsewhere()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("unit-admin", roles: "admin");
        using var user = await app.SignInAsync("unit-user");

        using var assigned = await admin.AssignAsync(user.Id, "auditor", RolesApp.Unit);
        await app.SignInAgainAsync(user);
        var here = await user.AccessAsync(RolesApp.Unit);
        var elsewhere = await user.AccessAsync(Guid.NewGuid());
        using var removed = await admin.RemoveAsync(user.Id, "auditor", RolesApp.Unit);
        await app.SignInAgainAsync(user);
        var after = await user.AccessAsync(RolesApp.Unit);

        await assigned.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal((false, true, true), (here.IsEverywhere, here.IsOnUnit, here.IsOnAnyLevel));
        Assert.False(elsewhere.IsOnUnit);
        Assert.False(after.IsOnAnyLevel);
    }

    [Fact]
    public async Task A_role_for_the_whole_tenant_counts_on_every_unit()
    {
        await using var app = await StartAsync();
        using var user = await app.SignInAsync("tenant-wide", roles: "auditor");

        var access = await user.AccessAsync(RolesApp.Unit);

        Assert.Equal((true, true), (access.IsEverywhere, access.IsOnUnit));
    }

    [Fact]
    public async Task A_role_goes_only_where_the_code_says_and_only_on_a_unit_that_exists()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("level-admin", roles: "admin");

        using var tellerOnUnit = await admin.AssignAsync(admin.Id, "teller", RolesApp.Unit);
        using var unknownUnit = await admin.AssignAsync(admin.Id, "auditor", Guid.NewGuid());

        await tellerOnUnit.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.role-level");
        await unknownUnit.AssertProblemAsync(HttpStatusCode.NotFound, "units.not-found");
    }

    [Fact]
    public async Task The_limit_counts_per_level_and_a_repeated_request_is_no_second_role()
    {
        await using var app = await RolesApp.StartAsync(
            database.Database.ConnectionString,
            roles: roles => roles.LimitRolesPerUser(1));
        using var admin = await app.SignInAsync("limit-admin", roles: "admin");
        using var user = await app.SignInAsync("limit-user");

        using var first = await admin.AssignAsync(user.Id, "teller");
        using var again = await admin.AssignAsync(user.Id, "teller");
        using var onUnit = await admin.AssignAsync(user.Id, "auditor", RolesApp.Unit);
        using var tooMany = await admin.AssignAsync(user.Id, "auditor");

        await first.AssertStatusAsync(HttpStatusCode.NoContent);
        await again.AssertStatusAsync(HttpStatusCode.NoContent);
        await onUnit.AssertStatusAsync(HttpStatusCode.NoContent);
        await tooMany.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "identity.too-many-roles");
    }

    [Fact]
    public async Task Changes_at_the_same_moment_are_all_kept()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("race-admin", roles: "admin");
        using var user = await app.SignInAsync("race-user");

        var responses = await Task.WhenAll(
            admin.AssignAsync(user.Id, "teller"),
            admin.AssignAsync(user.Id, "auditor"),
            admin.AssignAsync(user.Id, "helper"));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
        Assert.Equal(["auditor", "helper", "teller"], await admin.RolesOfAsync(user.Id));
        Array.ForEach(responses, response => response.Dispose());
    }

    [Fact]
    public async Task Every_change_of_a_role_or_an_assignment_is_recorded_with_who_did_it()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("audit-admin", roles: "admin");
        using var user = await app.SignInAsync("audit-user");
        var role = await admin.CreateAsync("Audited", IdentityApp.ReadAccounts);
        using var edited = await admin.EditAsync(role, "Audited", IdentityApp.OpenAccounts);
        using var assigned = await admin.AssignAsync(user.Id, role.Role);
        using var disabled = await admin.PostAsync("helper", "disable");
        using var enabled = await admin.PostAsync("helper", "enable");
        using var deleted = await admin.DeleteAsync(role.Role);

        var records = (await database.Database.ReadOutboxAsync("identity", "identity.audit-recorded.v1", Cancel))
            .Select(message => message.Body)
            .Where(record => record.GetProperty("userId").GetString() == admin.Id.ToString())
            .Select(record => (
                record.GetProperty("scopeKey").GetString(),
                record.GetProperty("entityType").GetString(),
                record.GetProperty("entityId").GetString()))
            .ToList();

        Assert.Equivalent(
            new (string?, string?, string?)[]
            {
                (SecurityEventKeys.SignedIn, "user", admin.Id.ToString()),
                (SecurityEventKeys.SignedIn, "user", admin.Id.ToString()),   // again with the role
                ("audit.identity.role-created", "role", role.Role),
                ("audit.identity.role-edited", "role", role.Role),
                ("audit.identity.role-assigned", "role-assignment", user.Id.ToString()),
                ("audit.identity.role-disabled", "role", "helper"),
                ("audit.identity.role-enabled", "role", "helper"),
                ("audit.identity.role-deleted", "role", role.Role),
                ("audit.identity.role-deleted", "role-assignment", user.Id.ToString()),
                (SecurityEventKeys.RolesChanged, "user", user.Id.ToString()),
                (SecurityEventKeys.RolesChanged, "user", user.Id.ToString()),
            },
            records,
            strict: true);
    }

    [Fact]
    public async Task A_role_on_a_unit_is_a_security_event_that_names_the_unit()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("security-admin", roles: "admin");
        using var user = await app.SignInAsync("security-user");

        using var assigned = await admin.AssignAsync(user.Id, "auditor", RolesApp.Unit);

        var record = Assert.Single(
            await database.Database.ReadOutboxAsync("identity", "identity.audit-recorded.v1", Cancel),
            message => message.Body.GetProperty("scopeKey").GetString() == SecurityEventKeys.RolesChanged
                && message.Body.GetProperty("entityId").GetString() == user.Id.ToString()).Body;
        Assert.Equal(
            ($"auditor@{RolesApp.Unit}", admin.Id.ToString()),
            (
                record.GetProperty("scopeParameters").GetProperty("added").GetProperty("value").GetString(),
                record.GetProperty("userId").GetString()));
    }

    [Fact]
    public async Task The_event_lists_the_roles_of_the_tenant_not_those_on_a_unit()
    {
        await using var app = await StartAsync();
        using var admin = await app.SignInAsync("event-admin", roles: "admin");
        using var user = await app.SignInAsync("event-user");

        using var onUnit = await admin.AssignAsync(user.Id, "auditor", RolesApp.Unit);
        using var assigned = await admin.AssignAsync(user.Id, "teller");

        var changed = Assert.Single(
            await database.Database.ReadOutboxAsync("identity", "identity.app-user-roles-changed.v1", Cancel),
            message => message.Body.GetProperty("appUserId").GetString() == user.Id.ToString());
        Assert.Equal(["teller"], changed.Body.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
    }

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(database.Database.ConnectionString);
}
