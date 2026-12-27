using System.Net;
using Moderato.Testing.Integration;
//#if (requiresPermission)
using ModeratoModule.Application.Contracts.ModeratoArea;
//#endif
//#if (isLookup)
using ModeratoModule.Application.Contracts.ModeratoArea.Queries;
//#endif
//#if (isPage)
using ModeratoModule.Application.Contracts.ModeratoArea.Responses;
//#elseif (isCommand)
using ModeratoModule.Application.Contracts.ModeratoArea.Requests;
//#endif
//#if (isGet)
using ModeratoModule.Domain.Shared;
//#endif
using ModeratoModule.IntegrationTests.Fixtures;

namespace ModeratoModule.IntegrationTests.ModeratoArea;

[Trait("Category", "slow")]
public sealed class ModeratoFeatureOverHttp(
    ModeratoModuleApi api
) : IClassFixture<ModeratoModuleApi>
{
//#if (!isGet)
    private const string Route = "/api/moderato-module/moderato-area";

//#endif
//#if (!isCommand)
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

//#endif
//#if (isGet)
    [Fact]
    public async Task GET_and_HEAD_answer_the_version_as_ETag_and_HEAD_has_no_body()
    {
        using var client = Reader();
        var route = RouteOf(await ExistingAsync());

        using var get = await client.GetAsync(route, Cancellation);
        using var headRequest = new HttpRequestMessage(HttpMethod.Head, route);
        using var head = await client.SendAsync(headRequest, Cancellation);

        await get.AssertStatusAsync(HttpStatusCode.OK);
        await head.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(get.AssertETag(), head.AssertETag());
        Assert.Empty(await head.Content.ReadAsByteArrayAsync(Cancellation));
    }

    [Fact]
    public async Task The_current_ETag_in_If_None_Match_is_answered_with_304()
    {
        using var client = Reader();
        var route = RouteOf(await ExistingAsync());
        using var first = await client.GetAsync(route, Cancellation);
        using var request = new HttpRequestMessage(HttpMethod.Get, route).WithIfNoneMatch(first.AssertETag());

        using var second = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task An_ID_that_does_not_exist_is_not_found()
    {
        using var client = Reader();

        using var response = await client.GetAsync(RouteOf(NewId()), Cancellation);

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "moderato-area.not-found");
    }

//#if (requiresPermission)
    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        using var other = api.UserClient("user-2", "some.other.permission");
        using var anonymous = api.CreateAnonymousClient();
        var route = RouteOf(NewId());

        using var forbidden = await other.GetAsync(route, Cancellation);
        using var unauthorized = await anonymous.GetAsync(route, Cancellation);

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }

    private HttpClient Reader() =>
        api.UserClient("user-1", ModeratoFeaturePermissions.Required);
//#else
    private HttpClient Reader() => api.CreateAnonymousClient();
//#endif

    private static Task<ModeratoAggregateId> ExistingAsync() =>
        throw new NotImplementedException(
            "Create a ModeratoAggregate through its create use case (or the DbContext) and return its ID.");

    private static ModeratoAggregateId NewId() => new(Guid.CreateVersion7());

    private static Uri RouteOf(ModeratoAggregateId id) =>
        new($"/api/moderato-module/moderato-area/{id}", UriKind.Relative);
//#else
//#if (requiresPermission)
    [Fact]
    public async Task A_caller_with_the_permission_gets_the_success_response()
    {
        using var client = api.UserClient("user-1", ModeratoFeaturePermissions.Required);

        using var response = await CallAsync(client);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        using var other = api.UserClient("user-2", "some.other.permission");
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await CallAsync(other);
        using var unauthorized = await CallAsync(anonymous);

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
//#else
    [Fact]
    public async Task Anyone_gets_the_success_response_without_signing_in()
    {
        using var anonymous = api.CreateAnonymousClient();

        using var response = await CallAsync(anonymous);

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }
//#endif

//#if (isPage)
    [Fact]
    public async Task A_search_keeps_only_the_items_whose_name_contains_it()
    {
        await CreateAsync("Blue example");
        await CreateAsync("Red example");
//#if (requiresPermission)
        using var client = api.UserClient("user-1", ModeratoFeaturePermissions.Required);
//#else
        using var client = api.CreateAnonymousClient();
//#endif

        using var response = await CallAsync(client, "blue");

        var page = await response.ReadPageAsync<ModeratoFeatureItem>(Cancellation);
        Assert.Equal("Blue example", Assert.Single(page.Items).Name);
    }

    private static Task CreateAsync(string name) =>
        throw new NotImplementedException(
            $"Create the ModeratoAggregate '{name}' through its create use case (or the DbContext).");

//#if (isLookup)
    private static Task<HttpResponseMessage> CallAsync(HttpClient client, string? search = null) =>
        client.SendAsync(HttpMethod.Query, Route, new ModeratoFeatureQuery { Search = search });
//#else
    private static Task<HttpResponseMessage> CallAsync(HttpClient client, string? search = null) =>
        client.SendAsync(HttpMethod.Get, $"{Route}?search={search}");
//#endif
//#else
    private static Task<HttpResponseMessage> CallAsync(HttpClient client) =>
        client.SendAsync(HttpMethod.Post, Route, new ModeratoFeatureRequest { Name = "Example" });
//#endif
//#endif
}
