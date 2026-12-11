using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// <c>compose/keycloak-realm.json</c> (the local identity provider) agrees with the host's configuration: the users' tenants are the
/// configured tenants (two users each, so concurrency flows have two buyers), and every role of <c>Moderato:Bff:RolePermissions</c>
/// is a realm role. Renaming a tenant or adding a role edits both.
/// </summary>
public sealed class ProvisioningTheLocalIdentityProvider(AppHost host) : IClassFixture<AppHost>
{
    private static JsonNode Realm => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose", "keycloak-realm.json")))!;

    private IConfiguration Configuration => host.Services.GetRequiredService<IConfiguration>();

    [Fact]
    public void Every_configured_tenant_has_two_users_in_the_realm_and_no_user_has_an_unknown_tenant()
    {
        var tenants = Configuration.GetSection("Moderato:MultiTenancy:Tenants").GetChildren().Select(tenant => tenant["Id"]!).Order().ToArray();
        var userTenants = Realm["users"]!.AsArray().Select(user => user!["attributes"]!["tenant_id"]![0]!.GetValue<string>()).ToArray();

        Assert.Equal(tenants, userTenants.Distinct().Order());
        Assert.All(tenants, tenant => Assert.True(userTenants.Count(userTenant => userTenant == tenant) >= 2, $"tenant '{tenant}' needs two realm users"));
    }

    [Fact]
    public void Every_role_with_permissions_exists_in_the_realm()
    {
        var realmRoles = Realm["roles"]!["realm"]!.AsArray().Select(role => role!["name"]!.GetValue<string>()).ToArray();
        var mapped = Configuration.GetSection("Moderato:Bff:RolePermissions").GetChildren().Select(role => role.Key);

        Assert.All(mapped, role => Assert.Contains(role, realmRoles));
    }
}
