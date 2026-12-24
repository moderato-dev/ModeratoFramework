using System.Net;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Halls;

[Trait("Category", "slow")]
public sealed class GetHallOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    [Fact]
    public async Task A_hall_is_read_with_its_version_as_ETag_and_HEAD_answers_without_a_body()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();
        using var reader = api.Reader();

        using var get = await reader.SendAsync(HttpMethod.Get, $"/api/catalog/halls/{hallId}");
        using var head = await reader.SendAsync(HttpMethod.Head, $"/api/catalog/halls/{hallId}");

        Assert.Equal("\"1\"", get.AssertETag().Tag);
        Assert.Equal((HttpStatusCode.OK, "\"1\""), (head.StatusCode, head.AssertETag().Tag));
        Assert.Empty(await head.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_current_ETag_in_If_None_Match_is_answered_with_304()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();
        using var first = await manager.SendAsync(HttpMethod.Get, $"/api/catalog/halls/{hallId}");

        using var second = await manager.SendAsync(
            HttpMethod.Get,
            $"/api/catalog/halls/{hallId}",
            configure: request => request.WithIfNoneMatch(first.AssertETag()));

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task Another_tenants_hall_does_not_exist()
    {
        using var acme = api.Manager(CatalogApi.Acme);
        var hallId = await acme.CreateHallAsync();
        using var globex = api.Manager(CatalogApi.Globex);

        using var response = await globex.SendAsync(HttpMethod.Get, $"/api/catalog/halls/{hallId}");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "halls.not-found");
    }

    [Fact]
    public async Task An_ID_that_is_not_a_hall_ID_is_a_bad_request()
    {
        using var reader = api.Reader();

        using var response = await reader.SendAsync(HttpMethod.Get, "/api/catalog/halls/not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
