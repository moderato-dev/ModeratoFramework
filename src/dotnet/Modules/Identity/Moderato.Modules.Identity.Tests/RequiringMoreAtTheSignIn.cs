using System.Net;
using System.Text.Json.Nodes;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Jobs;
using Moderato.Jobs.InMemory;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Settings;
using Moderato.Modules.Settings.Migrations;

namespace Moderato.Modules.Identity.Tests;

// The app asks a second step of role "teller"; a tenant can ask it of more roles, never of fewer.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RequiringMoreAtTheSignIn(
    TestSqlServer sqlServer
) : IAsyncLifetime
{
    private const string Path = "/api/moderato/identity/sign-in-requirements";

    private readonly PerTenantIdentityDatabase _database = new(sqlServer);

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        SettingsMigrations.MigrateUp(_database.Database.ConnectionString);
    }

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task The_next_request_of_an_open_session_in_that_role_gets_the_extra_step()
    {
        await using var app = await StartAsync();
        using var admin = await SignInWithAsync(app, "admin", "mfa");
        using var auditor = await app.SignInAsync("auditor", roles: "auditor");
        using var elsewhere = await app.SignInAsync("auditor", TestTenants.Globex, "auditor");
        var before = await auditor.MeAsync();

        using var changed = await ChangeAsync(admin, "teller", "auditor");

        await changed.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.OK, before);
        using var asked = await auditor.SendAsync(HttpMethod.Get, "/me");
        await asked.AssertProblemAsync(HttpStatusCode.Unauthorized, BffProblemCodes.SignInNotReported);
        Assert.Equal(HttpStatusCode.OK, await elsewhere.MeAsync());
        Assert.Equal(["auditor", "teller"], Asked(await ReadAsync(admin)));

        using var undone = await ChangeAsync(admin, "teller");

        await undone.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.OK, await auditor.MeAsync());
    }

    [Fact]
    public async Task A_requirement_of_the_app_cannot_be_left_out()
    {
        await using var app = await StartAsync();
        using var admin = await SignInWithAsync(app, "admin", "mfa");

        using var refused = await ChangeAsync(admin, "auditor");
        using var unknown = await ChangeAsync(admin, "teller", "nobody");

        await refused.AssertProblemAsync(
            HttpStatusCode.UnprocessableEntity,
            "identity.sign-in-requirement-fixed");
        await unknown.AssertStatusAsync(HttpStatusCode.BadRequest);
        var roles = (await ReadAsync(admin)).Roles;
        Assert.Equal("teller", Assert.Single(roles, role => role.IsFixed).Role);
        Assert.Equal("teller", Assert.Single(roles, role => role.HasSecondStep).Role);
    }

    // The last administrator could not come back in.
    [Fact]
    public async Task An_administrator_without_a_second_step_of_their_own_first_does_one()
    {
        await using var app = await StartAsync();
        using var withPassword = await SignInWithAsync(app, "admin", "pwd");
        using var unreported = await SignInWithAsync(app, "second", null);

        using var refused = await ChangeAsync(withPassword, "teller", "admin");
        using var alsoRefused = await ChangeAsync(unreported, "teller", "admin");

        await refused.AssertProblemAsync(HttpStatusCode.Unauthorized, BffProblemCodes.SecondStepRequired);
        await alsoRefused.AssertProblemAsync(HttpStatusCode.Unauthorized, BffProblemCodes.SignInNotReported);
        Assert.Equal(["teller"], Asked(await ReadAsync(withPassword)));
    }

    [Fact]
    public async Task A_role_on_one_unit_counts_too()
    {
        await using var app = await StartAsync();
        using var admin = await SignInWithAsync(app, "admin", "mfa");
        using var user = await app.SignInAsync("user");
        using var assigned = await admin.AssignAsync(user.Id, "auditor", RolesApp.Unit);
        await assigned.AssertStatusAsync(HttpStatusCode.NoContent);
        await app.SignInAgainAsync(user);

        using var changed = await ChangeAsync(admin, "teller", "auditor");

        await changed.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.Unauthorized, await user.MeAsync());
    }

    [Fact]
    public async Task Who_does_not_manage_the_settings_of_the_tenant_sees_and_changes_nothing()
    {
        await using var app = await StartAsync();
        using var helper = await SignInWithAsync(app, "helper", "mfa");

        using var read = await helper.SendAsync(HttpMethod.Get, Path);
        using var changed = await ChangeAsync(helper, "teller", "auditor");

        await read.AssertStatusAsync(HttpStatusCode.Forbidden);
        await changed.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    private Task<RolesApp> StartAsync() => RolesApp.StartAsync(
        _database.Database.ConnectionString,
        identity: identity => identity.AddRole("security", RoleLevels.Tenant, BffPermissions.SettingsManageTenant),
        arrange: builder =>
        {
            builder.AddModeratoSignInRequirements(requirements => requirements
                .ForRole("teller", SignInRequirement.SecondStep)
                .LetTenantsRequireMore());
            builder.AddSettingsModule(settings => settings.UseSqlServer(_database.Database.ConnectionString));
            builder.AddModeratoJobs(jobs => jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = false));
        });

    // Subject "helper" manages no settings; the others do.
    private static async Task<RolesApp.RolesUser> SignInWithAsync(RolesApp app, string subject, string? method)
    {
        var user = await app.SignInAsync(
            subject,
            roles: subject == "helper" ? ["helper"] : ["admin", "security"]);
        user.ProviderClaims = method is null ? null : new JsonObject { ["amr"] = new JsonArray(method) };
        await app.SignInAgainAsync(user);
        return user;
    }

    private static Task<HttpResponseMessage> ChangeAsync(RolesApp.RolesUser user, params string[] roles) =>
        user.SendAsync(HttpMethod.Put, Path, new { secondStepRoles = roles });

    private static async Task<SignInRequirementsResponse> ReadAsync(RolesApp.RolesUser user)
    {
        using var response = await user.SendAsync(HttpMethod.Get, Path);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<SignInRequirementsResponse>(
            TestContext.Current.CancellationToken))!;
    }

    private static IEnumerable<string> Asked(SignInRequirementsResponse response) =>
        response.Roles.Where(role => role.HasSecondStep).Select(role => role.Role).Order();
}
