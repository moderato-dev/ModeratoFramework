using System.Net;
using Moderato.EntityFrameworkCore.Files.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Files.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MakingVariants(
    FilesDatabase database
) : IClassFixture<FilesDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_picked_up_image_gets_its_variants_next_to_it()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();

        var (eventId, fileId) = await app.CreateEventWithPhotoAsync(client, ResizingAnImage.Webp(64, 32));

        Assert.Equal(3, app.BlobsIn("documents").Count());
        using var response = await client.GetAsync(EventsApp.Url($"{eventId}/photo/thumbnail?fileId={fileId}"), Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task An_unknown_variant_name_gives_nothing_and_makes_nothing()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var (eventId, fileId) = await app.CreateEventWithPhotoAsync(client, ResizingAnImage.Webp(64, 32));

        using var response = await client.GetAsync(EventsApp.Url($"{eventId}/photo/999x999?fileId={fileId}"), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(3, app.BlobsIn("documents").Count());
    }

    [Fact]
    public async Task A_variant_has_the_access_rules_of_the_original()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var (eventId, fileId) = await app.CreateEventWithPhotoAsync(client, ResizingAnImage.Webp(64, 32));
        using var otherTenant = app.CreateClient(TestTenants.Globex);

        using var byTenant = await otherTenant.GetAsync(
            EventsApp.Url($"{eventId}/photo/thumbnail?fileId={fileId}"),
            Token);
        using var otherOwner = await client.GetAsync(
            EventsApp.Url($"{eventId + 1}/photo/thumbnail?fileId={fileId}"),
            Token);

        Assert.Equal(HttpStatusCode.NotFound, byTenant.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherOwner.StatusCode);
    }

    [Fact]
    public async Task Variants_disappear_with_the_original()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var (eventId, _) = await app.CreateEventWithPhotoAsync(client, ResizingAnImage.Webp(64, 32));

        using var deleted = await client.DeleteAsync(EventsApp.Url($"{eventId}"), Token);
        await app.RelayAsync();

        Assert.Empty(app.BlobsIn("documents"));
    }

    [Fact]
    public async Task Content_that_is_no_image_gives_no_variant_but_the_file_stays()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();

        var (eventId, fileId) = await app.CreateEventWithPhotoAsync(
            client,
            [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 0, 0, 0, 0]);

        Assert.Single(app.BlobsIn("documents"));
        using var response = await client.GetAsync(EventsApp.Url($"{eventId}/photo/thumbnail?fileId={fileId}"), Token);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
