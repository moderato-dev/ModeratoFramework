using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Units.Tests;

public sealed class NamingTheUnitInThePath
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("code").GetString();

    [Theory]
    [InlineData("/w/core/p/studio/where", "/w/core/p/studio /where studio")]
    [InlineData("/w/core/where", "/w/core /where core")]
    [InlineData("/where", " /where none")]
    public async Task The_app_sees_its_own_path_in_that_unit(string url, string expected)
    {
        await using var app = await TestApp.StartAsync();

        Assert.Equal(expected, await app.CreateClient().GetStringAsync(url, Cancellation));
    }

    [Theory]
    [InlineData("/w/nowhere/where")]
    [InlineData("/w/labs/p/studio/where")]
    [InlineData("/w/Not%20a%20slug/where")]
    public async Task A_unit_that_does_not_exist_there_is_404(string url)
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.CreateClient().GetAsync(url, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(UnitProblemCodes.UnitUnknown, await CodeAsync(response));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task An_old_slug_redirects_to_the_same_page(string method)
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.CreateClient().SendAsync(
            new HttpRequestMessage(new HttpMethod(method), "/w/old-core/p/studio/where?page=2"),
            Cancellation);

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("/w/core/p/studio/where?page=2", response.Headers.Location?.OriginalString);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Who_is_not_signed_in_does_not_find_out_which_units_exist()
    {
        await using var app = await TestApp.StartAsync();
        var anonymous = app.CreateClient(userId: null);

        var known = await anonymous.GetAsync("/w/core/items", Cancellation);
        var unknown = await anonymous.GetAsync("/w/nowhere/items", Cancellation);

        Assert.Equal(
            (HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized),
            (known.StatusCode, unknown.StatusCode));
    }

    [Fact]
    public async Task An_endpoint_of_a_project_does_not_exist_in_a_workspace()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.CreateClient().GetAsync("/w/core/tasks", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(UnitProblemCodes.UnitRequired, await CodeAsync(response));
        Assert.Equal("tasks", await app.CreateClient().GetStringAsync("/w/core/p/studio/tasks", Cancellation));
    }

    [Fact]
    public async Task A_write_in_an_archived_unit_says_why_it_is_refused()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.CreateClient().PostAsync("/w/core/p/website/save", content: null, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(UnitArchivedException.Code, await CodeAsync(response));
    }

    [Theory]
    [InlineData("/w/core/items", HttpStatusCode.OK)]
    [InlineData("/w/labs/items", HttpStatusCode.Forbidden)]
    public async Task The_permission_of_an_endpoint_is_asked_on_the_unit_of_the_request(
        string url,
        HttpStatusCode expected)
    {
        await using var app = await TestApp.StartAsync(services: services => services.AddScoped<IUnitAccess>(
            provider => new OnCore(provider.GetRequiredService<IUnitTree>())));

        // Signed in without the permission for the whole tenant: a role on the unit gives it.
        var response = await app.CreateClient(permission: "none").GetAsync(url, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task An_app_can_name_the_unit_its_own_way()
    {
        await using var app = await TestApp.StartAsync(units => units.UsePath<Project>(TestApp.Format)
            .UseResolver<QueryResolver>());
        var client = app.CreateClient();

        var response = await client.GetAsync($"/w/core/where?unit={TestApp.Labs}", Cancellation);

        Assert.Equal(" /where studio", await client.GetStringAsync($"/where?unit={TestApp.Studio}", Cancellation));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(UnitProblemCodes.UnitConflict, await CodeAsync(response));
    }

    [Theory]
    [InlineData("w/{workspace}/p/{project}")]
    [InlineData("/w/{workspace}")]
    [InlineData("/p/{project}/w/{workspace}")]
    [InlineData("/{workspace}/{project}")]
    [InlineData("/w/{workspace}/p/{project}/x")]
    [InlineData("/w/{workspace}//p/{project}")]
    public async Task Refuses_a_format_that_does_not_name_every_level(string format)
    {
        var error = await Assert.ThrowsAsync<ArgumentException>(
            () => TestApp.StartAsync(units => units.UsePath<Project>(format)));

        Assert.Contains("/w/{workspace}/p/{project}", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_app_that_does_not_choose_does_not_start()
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(() => TestApp.StartAsync(_ => { }));

        Assert.Contains("UsePath<Project>", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_link_to_a_unit_has_its_current_slugs()
    {
        await using var app = await TestApp.StartAsync();
        await using var scope = app.Services.CreateAsyncScope();
        var links = scope.ServiceProvider.GetRequiredService<UnitLinks>();

        Assert.Equal(
            ("/w/core/p/studio/items?page=2", "/w/core/items"),
            (await links.PathOfAsync(TestApp.Studio, "/items?page=2", Cancellation),
                await links.PathOfAsync(TestApp.Core, "/items", Cancellation)));
    }

    private sealed class OnCore(
        IUnitTree tree
    ) : IUnitAccess
    {
        public ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken) =>
            ValueTask.FromResult(VisibleUnits.Of(tree.Get(), [TestApp.Core]));
    }

    private sealed class QueryResolver : IUnitResolver
    {
        public ValueTask<UnitId?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult(UnitId.TryParse(context.Request.Query["unit"], null, out var id) ? id : (UnitId?)null);
    }
}
