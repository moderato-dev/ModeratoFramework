using Moderato.Auditing.Abstractions;
using System.Net;
using Catalog.Application.Contracts.Venues.Requests;
using Catalog.Application.Contracts.Venues.Responses;
using Catalog.Application.Venues;
using Catalog.Domain.Shared.Venues;
using Catalog.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Results;
using Moderato.Testing;
using Moderato.Testing.Integration;
using Moderato.Units.Abstractions;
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

    // The test sign-in gives a permission on every unit; a role on one venue is a fixed access here.
    private async Task<Result<RenameUnitError>> RenameAsManagerOfAsync(UnitId managed, UnitId venueId)
    {
        await using var scope = api.TenantScope(CatalogApi.Acme);
        var services = scope.ServiceProvider;
        var tree = await services.GetRequiredService<IUnitTree>().GetAsync(Cancellation);
        var handler = new RenameVenueHandler(
            new FixedAccess(VisibleUnits.Of(tree, [managed])),
            services.GetRequiredService<IUnitRepository<Venue>>(),
            services.GetRequiredService<IAuditScopeFactory>());
        var request = new RenameVenueRequest { Slug = UnitSlug.Parse(NewSlug(), null), Name = "Mine" };
        return await handler.HandleAsync(new RenameVenueCommand(venueId, request), Cancellation);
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
    public async Task Opening_and_renaming_a_venue_is_audited()
    {
        using var manager = api.Manager();
        var venueId = await OpenAsync(manager, NewSlug());

        using var response = await manager.SendAsync(
            HttpMethod.Put, $"{Route}/{venueId}", new { slug = NewSlug(), name = "Grand Theatre" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var records = (await CatalogTables.ReadOutboxAsync(api.Database.ConnectionString, $"venue:{venueId.Value}"))
            .Where(row => row.Type == "catalog.audit-recorded.v1")
            .Select(row => $"{row.BodyJson.GetProperty("scopeKey").GetString()}: {FieldsOf(row)}");
        Assert.Equal(["audit.venues.created: name, slug", "audit.venues.renamed: name, slug"], records.Order());

        static string FieldsOf(OutboxRow row) => string.Join(
            ", ",
            row.BodyJson.GetProperty("changes").EnumerateArray()
                .Select(change => change.GetProperty("field").GetString())
                .Order());
    }

    [Fact]
    public async Task A_slug_is_used_once_in_an_organisation()
    {
        using var manager = api.Manager();
        var slug = NewSlug();
        await OpenAsync(manager, slug);

        using var again = await manager.PostWithKeyAsync(Route, new { slug, name = "Another" });

        var problem = await again.AssertProblemAsync(HttpStatusCode.Conflict, "units.slug-taken");
        Assert.Contains("\"field\":\"Slug\"", problem.Extensions["fieldErrors"]?.ToString(), StringComparison.Ordinal);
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
    public async Task A_venue_is_not_renamed_to_a_slug_in_use()
    {
        using var manager = api.Manager();
        var used = NewSlug();
        await OpenAsync(manager, used);
        var venueId = await OpenAsync(manager, NewSlug());

        using var response = await manager.SendAsync(
            HttpMethod.Put, $"{Route}/{venueId}", new { slug = used, name = "Another" });

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "units.slug-taken");
        Assert.Contains("\"field\":\"Slug\"", problem.Extensions["fieldErrors"]?.ToString(), StringComparison.Ordinal);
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
    public async Task A_manager_of_one_venue_renames_only_that_one()
    {
        using var manager = api.Manager();
        var own = await OpenAsync(manager, NewSlug());
        var other = await OpenAsync(manager, NewSlug());

        var renamedOwn = await RenameAsManagerOfAsync(own, own);
        var renamedOther = await RenameAsManagerOfAsync(own, other);

        Assert.True(renamedOwn.IsSuccess, renamedOwn.ToString());
        renamedOther.AssertFailure().Is<UnitNotFoundError>();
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

    private sealed class FixedAccess(
        VisibleUnits visible
    ) : IUnitAccess
    {
        public ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken) =>
            ValueTask.FromResult(visible);
    }
}
