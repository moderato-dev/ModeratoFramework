using System.Text.Json.Nodes;
//#if (!singleTenant && !tenantDb)
using Microsoft.Extensions.Configuration;
//#endif
//#if (appUsers || (!singleTenant && !tenantDb))
using Microsoft.Extensions.DependencyInjection;
//#endif
//#if (appUsers)
using Moderato.AspNetCore.Identity;
//#endif
//#if (!singleTenant && !tenantDb)
using Moderato.MultiTenancy;
//#endif
using Moderato.Testing.Integration;
//#if (tenantDb)
using ModeratoApp.Host.Seeding;
//#endif

namespace ModeratoApp.ConventionTests;

//#if (singleTenant || (tenantDb && !appUsers))
public sealed class UsingTheFakeIdentityProvider
//#else
public sealed class UsingTheFakeIdentityProvider(
    AppHost host
) : IClassFixture<AppHost>
//#endif
{
    private static readonly IReadOnlyList<FakeOidcUser> Personas = FakeOidcProvider.ReadPersonas(
        Path.Combine(AppContext.BaseDirectory, "identity", "personas.json"));

    private static JsonNode FakeProvider => Json("tools", "FakeOidc", "appsettings.json")["FakeOidc"]!;

    private static JsonNode DevelopmentBff => Json("appsettings.Development.json")["Moderato"]!["Bff"]!;

//#if (authLocal)
    private static JsonNode HostRoles => Json("appsettings.json")["Moderato"]!["Bff"]!["RolePermissions"]!;

//#elseif (!appUsers)
    private static JsonNode HostRoles => DevelopmentBff["RolePermissions"]!;

//#endif
//#if (!singleTenant && !tenantDb)
    private IConfiguration Configuration => host.Services.GetRequiredService<IConfiguration>();

//#endif
//#if (singleTenant)
    [Fact]
    public void The_personas_have_the_roles_of_the_host_and_no_tenant()
    {
        var roles = HostRoles.AsObject().Select(role => role.Key).ToArray();

        Assert.True(Personas.Count >= 2);
        Assert.All(Personas, persona => Assert.Null(persona.TenantId));
        Assert.All(Personas.SelectMany(persona => persona.Roles), role => Assert.Contains(role, roles));
    }
//#else
    [Fact]
    public void The_personas_match_the_tenants_and_roles_of_the_host()
    {
//#if (tenantDb)
        var tenants = DemoData.Tenants.Select(tenant => $"{tenant.Id} {tenant.Slug}").Order().ToArray();
//#else
        var tenants = Configuration.GetSection(
            MultiTenancyOptions.SectionName).Get<MultiTenancyOptions>()!.Tenants.Select(
                tenant => $"{tenant.Id} {tenant.Slug}").Order().ToArray();
//#endif
//#if (appUsers)
        var roles = host.Services.GetRequiredService<IStaticRoles>().All.Select(role => role.Name).ToArray();
//#else
        var roles = HostRoles.AsObject().Select(role => role.Key).ToArray();
//#endif
        var members = Personas.Where(persona => persona.TenantId is not null).ToArray();

        Assert.Equal(
            tenants,
            members.Select(persona => $"{persona.TenantId} {persona.Tenant}").Distinct().Order());
        Assert.Contains(members.GroupBy(persona => persona.Tenant), tenant => tenant.Count() >= 2);
        Assert.All(Personas.SelectMany(persona => persona.Roles), role => Assert.Contains(role, roles));
    }
//#endif

    [Fact]
    public void The_development_authority_is_the_fake_provider_and_its_redirects_match_the_host()
    {
        var hostUrl = Json(
            "Properties",
            "launchSettings.json")["profiles"]![
                "ModeratoApp.Host"]!["applicationUrl"]!.GetValue<string>().Split(';')[0];
//#if (singleTenant)
        string[] hosts = [hostUrl];
//#else
        // A tenant's subdomain signs in at its own host name.
        string[] hosts = [hostUrl, hostUrl.Replace("//localhost", "//*.localhost", StringComparison.Ordinal)];
//#endif

        Assert.Equal(FakeProvider["Issuer"]!.GetValue<string>(), DevelopmentBff["Authority"]!.GetValue<string>());
        Assert.Equal(FakeProvider["ClientId"]!.GetValue<string>(), DevelopmentBff["ClientId"]!.GetValue<string>());
        Assert.Equal(
            hosts.Select(host => $"{host}/bff/signin-oidc"),
            FakeProvider["RedirectUris"]!.AsArray().Select(uri => uri!.GetValue<string>()));
        Assert.Equal(
            hosts.Select(host => $"{host}/bff/signout-callback-oidc"),
            FakeProvider["PostLogoutRedirectUris"]!.AsArray().Select(uri => uri!.GetValue<string>()));
    }

    [Fact]
    public void The_host_is_a_public_client_of_the_fake_provider_so_no_secret_is_committed()
    {
        Assert.Null(FakeProvider["ClientSecret"]);
        Assert.Null(DevelopmentBff["ClientSecret"]);
    }

    private static JsonNode Json(params string[] path) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "identity", .. path])))!;
}
