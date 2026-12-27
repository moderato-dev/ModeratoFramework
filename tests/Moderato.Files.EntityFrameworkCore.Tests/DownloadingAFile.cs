using System.Net;
using Microsoft.AspNetCore.Http.Timeouts;
using Moderato.AspNetCore.Endpoints;
using Moderato.Files.EntityFrameworkCore.Tests.Fixtures;

namespace Moderato.Files.EntityFrameworkCore.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class DownloadingAFile(
    FilesDatabase database
) : IClassFixture<FilesDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_file_is_an_attachment_that_no_cache_keeps_and_the_download_is_audited()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var eventId = await app.CreateEventWithFileAsync(client);
        using var reader = app.CreateClient(userId: "reader-1");

        using var response = await reader.GetAsync(EventsApp.Url($"{eventId}/floorplan"), Token);

        Assert.Equal("%PDF-plan", await response.Content.ReadAsStringAsync(Token));
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("plan.pdf", response.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.True(response.Headers.CacheControl?.NoStore);
        await app.RelayAsync();
        var record = Assert.Single(
            app.Audit,
            record => record.ScopeKey == "audit.files.downloaded" && record.EntityId == $"{eventId}");
        Assert.Equal(
            ("read", "read", "reader-1", "events", "event", $"{eventId}"),
            (record.Category, record.Action, record.UserId, record.Module, record.EntityType, record.EntityId));
    }

    [Fact]
    public async Task A_slow_download_is_not_cut_off_by_the_request_timeout()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);

        var download = app.EndpointOf("GET", "{id:long}/floorplan");

        Assert.NotNull(download.Metadata.GetMetadata<DisableRequestTimeoutAttribute>());
    }

    [Theory]
    [InlineData("{id:long}/floorplan")]
    [InlineData("floorplan/upload/{fileId:guid}/preview")]
    public async Task A_link_or_an_image_of_the_page_can_open_it(string pattern)
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);

        var endpoint = app.EndpointOf("GET", pattern);

        Assert.NotNull(endpoint.Metadata.GetMetadata<OpenedByBrowserMetadata>());
    }

    [Fact]
    public async Task A_container_that_redirects_gives_a_storage_link()
    {
        await using var app = await EventsApp.StartAsync(
            database.ConnectionString,
            settings: ("Moderato:Files:Containers:documents:Delivery", "Redirect"));
        using var client = app.CreateClient();
        var eventId = await app.CreateEventWithFileAsync(client);

        using var response = await client.GetAsync(EventsApp.Url($"{eventId}/floorplan"), Token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(
            "https://storage.example/documents/",
            response.Headers.Location?.AbsoluteUri,
            StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("Reads", HttpStatusCode.InternalServerError)]
    [InlineData("Basic", HttpStatusCode.OK)]
    public async Task A_download_that_cannot_be_recorded_fails_only_where_reads_are_audited(
        string level,
        HttpStatusCode expected)
    {
        await using var app = await EventsApp.StartAsync(
            database.ConnectionString,
            settings: ("Test:EventAuditLevel", level));
        using var client = app.CreateClient();
        var eventId = await app.CreateEventWithFileAsync(client);
        app.BreakSaves(isOn: true);

        using var response = await client.GetAsync(EventsApp.Url($"{eventId}/floorplan"), Token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Another_tenant_and_an_event_without_a_file_get_404()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        using var otherTenant = app.CreateClient(TestTenants.Globex);
        var eventId = await app.CreateEventWithFileAsync(client);

        using var foreign = await otherTenant.GetAsync(EventsApp.Url($"{eventId}/floorplan"), Token);
        using var unknown = await client.GetAsync(EventsApp.Url("999999/floorplan"), Token);

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }
}
