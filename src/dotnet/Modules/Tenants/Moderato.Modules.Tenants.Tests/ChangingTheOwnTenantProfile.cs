using System.Net;
using System.Net.Http.Headers;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Tenants.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingTheOwnTenantProfile(
    TenantsDatabase database
) : IClassFixture<TenantsDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_admin_of_a_tenant_changes_name_and_contact_and_the_slug_stays()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var client = Editor(app, tenant);

        var before = await client.GetFromJsonAsync<TenantProfileResponse>(TenantsApp.Url("/current"), Token);
        using var saved = await Change(client, before!.Version, "Acme Europe", "Jo Peeters", " jo@acme.example ");
        var after = await client.GetFromJsonAsync<TenantProfileResponse>(TenantsApp.Url("/current"), Token);
        var read = await app.Catalog.FindBySlugAsync(tenant.Slug, Token);

        await saved.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(
            ("Acme Europe", "Jo Peeters", "jo@acme.example", tenant.Slug.Value),
            (after!.Name, after.ContactName, after.ContactEmail, read!.Slug.Value));
    }

    [Fact]
    public async Task An_empty_contact_clears_it()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var client = Editor(app, tenant);
        using var first = await Change(client, tenant.Version, "Name", "Jo", "jo@acme.example");

        var current = await client.GetFromJsonAsync<TenantProfileResponse>(TenantsApp.Url("/current"), Token);
        using var cleared = await Change(client, current!.Version, "Name", " ", "");
        var after = await client.GetFromJsonAsync<TenantProfileResponse>(TenantsApp.Url("/current"), Token);

        await cleared.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal((null, null), (after!.ContactName, after.ContactEmail));
    }

    [Fact]
    public async Task A_contact_that_is_no_email_address_and_an_empty_name_are_refused()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var client = app.CreateClient(tenant.TenantId, TenantsPermissions.ProfileEdit);

        using var contact = await Change(client, tenant.Version, "Name", "Jo", "not an address");
        using var name = await Change(client, tenant.Version, " ", "Jo", "jo@acme.example");

        await contact.AssertProblemAsync(HttpStatusCode.BadRequest, "tenants.contact-invalid");
        await name.AssertStatusAsync(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_change_on_an_old_version_is_refused()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var client = app.CreateClient(tenant.TenantId, TenantsPermissions.ProfileEdit);
        using var first = await Change(client, tenant.Version, "First", null, null);

        using var stale = await Change(client, tenant.Version, "Second", null, null);

        await stale.AssertStatusAsync(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task Without_the_permission_nothing_is_read_or_changed()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var tenant = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var client = app.CreateClient(tenant.TenantId, TenantsPermissions.Read);

        using var read = await client.GetAsync(TenantsApp.Url("/current"), Token);
        using var change = await Change(client, tenant.Version, "Other", null, null);

        await read.AssertStatusAsync(HttpStatusCode.Forbidden);
        await change.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_profile_belongs_to_the_tenant_of_the_request_and_a_platform_request_has_none()
    {
        await using var app = await TenantsApp.StartAsync(database.ConnectionString);
        var mine = await app.CreateTenantAsync(TenantsApp.NewSlug());
        var other = await app.CreateTenantAsync(TenantsApp.NewSlug());
        using var client = app.CreateClient(mine.TenantId, TenantsPermissions.ProfileEdit);
        using var changed = await Change(client, mine.Version, "Mine", null, null);
        using var platform = app.CreateClient(null, TenantsPermissions.ProfileRead);

        using var theirs = await app.CreateClient(other.TenantId, TenantsPermissions.ProfileRead)
            .GetAsync(TenantsApp.Url("/current"), Token);
        var untouched = await theirs.Content.ReadFromJsonAsync<TenantProfileResponse>(Token);
        using var noTenant = await platform.GetAsync(TenantsApp.Url("/current"), Token);

        Assert.Equal(other.Name, untouched!.Name);
        using var noTenantChange = await Change(
            app.CreateClient(null, TenantsPermissions.ProfileEdit), 1, "Mine", null, null);

        await noTenant.AssertProblemAsync(HttpStatusCode.Forbidden, "tenancy.tenant-required");
        await noTenantChange.AssertProblemAsync(HttpStatusCode.Forbidden, "tenancy.tenant-required");
    }

    private static HttpClient Editor(TenantsApp app, TenantResponse tenant) =>
        app.CreateClient(tenant.TenantId, TenantsPermissions.ProfileRead, TenantsPermissions.ProfileEdit);

    private static Task<HttpResponseMessage> Change(
        HttpClient client,
        long version,
        string name,
        string? contactName,
        string? contactEmail)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, TenantsApp.Url("/current"))
        {
            Content = JsonContent.Create(new { name, contactName, contactEmail }),
        };
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{version}\""));
        return client.SendAsync(request, Token);
    }
}
