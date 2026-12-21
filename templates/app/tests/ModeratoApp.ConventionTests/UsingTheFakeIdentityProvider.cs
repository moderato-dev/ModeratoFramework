using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.Testing.Integration;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// The fake OpenID Connect provider (<c>tools/FakeOidc</c>, ADR-0036) agrees with the host: the personas of
/// <c>personas.json</c>
/// sign in to the configured tenants (two in at least one tenant, so concurrency flows have two users) with roles that
/// have permissions, and in Development the host's authority, client and redirects are the fake provider's. Renaming a
/// tenant, adding a role or moving the host's port edits both.
/// </summary>
public sealed class UsingTheFakeIdentityProvider(
    AppHost host
) : IClassFixture<AppHost>
{
    private static readonly IReadOnlyList<FakeOidcUser> Personas = FakeOidcProvider.ReadPersonas(
        Path.Combine(AppContext.BaseDirectory, "identity", "personas.json"));

    private static JsonNode FakeProvider => Json("tools", "FakeOidc", "appsettings.json")["FakeOidc"]!;

    private static JsonNode DevelopmentBff => Json("appsettings.Development.json")["Moderato"]!["Bff"]!;

    private IConfiguration Configuration => host.Services.GetRequiredService<IConfiguration>();

    [Fact]
    public void The_personas_match_the_tenants_and_roles_of_the_host()
    {
        var tenants = Configuration.GetSection(
            MultiTenancyOptions.SectionName).Get<MultiTenancyOptions>()!.Tenants.Select(
                tenant => tenant.Id).Order().ToArray();
        var roles = DevelopmentBff["RolePermissions"]!.AsObject().Select(role => role.Key).ToArray();

        Assert.Equal(tenants, Personas.Select(persona => persona.Tenant!).Distinct().Order());
        Assert.Contains(Personas.GroupBy(persona => persona.Tenant), tenant => tenant.Count() >= 2);
        Assert.All(Personas.SelectMany(persona => persona.Roles), role => Assert.Contains(role, roles));
    }

    [Fact]
    public void The_development_authority_is_the_fake_provider_and_its_redirects_match_the_host()
    {
        var hostUrl = Json(
            "Properties",
            "launchSettings.json")["profiles"]![
                "ModeratoApp.Host"]!["applicationUrl"]!.GetValue<string>().Split(';')[0];

        Assert.Equal(FakeProvider["Issuer"]!.GetValue<string>(), DevelopmentBff["Authority"]!.GetValue<string>());
        Assert.Equal(FakeProvider["ClientId"]!.GetValue<string>(), DevelopmentBff["ClientId"]!.GetValue<string>());
        Assert.Equal(
            FakeProvider["ClientSecret"]!.GetValue<string>(),
            DevelopmentBff["ClientSecret"]!.GetValue<string>());
        Assert.Equal(
            [$"{hostUrl}/bff/signin-oidc"],
            FakeProvider["RedirectUris"]!.AsArray().Select(uri => uri!.GetValue<string>()));
        Assert.Equal(
            [$"{hostUrl}/bff/signout-callback-oidc"],
            FakeProvider["PostLogoutRedirectUris"]!.AsArray().Select(uri => uri!.GetValue<string>()));
    }

    private static JsonNode Json(params string[] path) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "identity", .. path])))!;
}
