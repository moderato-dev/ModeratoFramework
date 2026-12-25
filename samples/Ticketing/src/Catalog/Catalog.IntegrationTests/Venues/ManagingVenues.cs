using System.Net;
using Catalog.Application.Contracts.Venues;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;
using Moderato.Units.Primitives;

namespace Catalog.IntegrationTests.Venues;

[Trait("Category", "slow")]
public sealed class ManagingVenues(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private const string Route = "/api/catalog/venues";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string NewSlug() => $"venue-{Guid.CreateVersion7():N}"[..30];

    private static async Task<UnitId> OpenAsync(HttpClient manager, string slug)
    {
        using var response = await manager.PostWithKeyAsync(Route, new { slug, name = "City Theatre" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadAsync<CreateVenueResponse>()).VenueId;
    }

    [Fact]
    public async Task A_new_venue_has_its_own_address()
    {
        using var manager = api.Manager();
        var slug = NewSlug();

        await OpenAsync(manager, slug);

        using var known = await manager.GetAsync(
            new Uri($"/v/{slug}/api/catalog/halls", UriKind.Relative), Cancellation);
        using var unknown = await manager.GetAsync(
            new Uri($"/v/{NewSlug()}/api/catalog/halls", UriKind.Relative), Cancellation);
        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "units.unknown");
    }

    [Fact]
    public async Task A_slug_is_used_once_in_an_organisation()
    {
        using var manager = api.Manager();
        var slug = NewSlug();
        await OpenAsync(manager, slug);

        using var again = await manager.PostWithKeyAsync(Route, new { slug, name = "Another" });

        await again.AssertProblemAsync(HttpStatusCode.Conflict, "units.slug-taken");
        using var otherOrganisation = api.Manager(CatalogApi.Globex);
        await OpenAsync(otherOrganisation, slug);
    }

    [Fact]
    public async Task A_manager_of_the_venue_renames_it()
    {
        using var manager = api.Manager();
        var venueId = await OpenAsync(manager, NewSlug());
        var renamed = NewSlug();

        using var response = await manager.SendAsync(
            HttpMethod.Put, $"{Route}/{venueId}", new { slug = renamed, name = "Grand Theatre" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var atNewAddress = await manager.GetAsync(
            new Uri($"/v/{renamed}/api/catalog/halls", UriKind.Relative), Cancellation);
        Assert.Equal(HttpStatusCode.OK, atNewAddress.StatusCode);
    }

    [Fact]
    public async Task Someone_without_the_right_does_not_find_the_venue()
    {
        using var manager = api.Manager();
        var venueId = await OpenAsync(manager, NewSlug());
        using var reader = api.Reader();

        using var response = await reader.SendAsync(
            HttpMethod.Put, $"{Route}/{venueId}", new { slug = NewSlug(), name = "Mine" });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "units.not-found");
    }

    [Fact]
    public async Task Opening_a_venue_needs_the_right_on_the_organisation()
    {
        using var reader = api.Reader();

        using var response = await reader.PostWithKeyAsync(Route, new { slug = NewSlug(), name = "Mine" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_access_of_a_venue_tells_who_manages_it()
    {
        using var manager = api.Manager();
        var slug = NewSlug();
        await OpenAsync(manager, slug);
        using var reader = api.Reader();
        var address = new Uri($"/v/{slug}{Route}/access", UriKind.Relative);

        using var asManager = await manager.GetAsync(address, Cancellation);
        using var asReader = await reader.GetAsync(address, Cancellation);

        Assert.True((await asManager.ReadAsync<VenueAccessResponse>()).CanManage);
        Assert.False((await asReader.ReadAsync<VenueAccessResponse>()).CanManage);
    }
}
