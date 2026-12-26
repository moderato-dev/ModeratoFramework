using System.Net;
using Moderato.Files;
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
    public async Task An_image_with_too_many_pixels_is_refused_when_its_content_arrives()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var png = ResizingAnImage.Webp(8000, 8000);
        var started = await EventsApp.StartUploadAsync(client, "photo.webp", png.Length, "photo");
        using var content = new ByteArrayContent(png);

        using var response = await client.PutAsync(
            EventsApp.Url($"photo/upload/{started.FileId}/content"),
            content,
            Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "files.image-too-large",
            await response.Content.ReadAsStringAsync(Token),
            StringComparison.Ordinal);
        Assert.Empty(app.Store.Blobs);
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

    [Fact]
    public async Task A_container_that_redirects_gives_no_link_to_a_variant_that_is_not_there()
    {
        await using var app = await EventsApp.StartAsync(
            database.ConnectionString,
            settings: ("Moderato:Files:Containers:documents:Delivery", "Redirect"));
        using var client = app.CreateClient();
        var (eventId, fileId) = await app.CreateEventWithPhotoAsync(client, ResizingAnImage.Webp(64, 32));
        var url = EventsApp.Url($"{eventId}/photo/thumbnail?fileId={fileId}");
        using var made = await client.GetAsync(url, Token);
        var thumbnails = app.Store.Blobs.Keys.Where(blob => blob.Key.Contains("--thumbnail", StringComparison.Ordinal));
        foreach (var blob in thumbnails.ToList())
            app.Store.Blobs.Remove(blob);

        using var missing = await client.GetAsync(url, Token);

        Assert.Equal(HttpStatusCode.Redirect, made.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task The_cleanup_deletes_variants_without_an_original_whatever_their_name()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var (_, _) = await app.CreateEventWithPhotoAsync(client, ResizingAnImage.Webp(64, 32));
        var folder = app.BlobsIn("documents").First(key => !key.Contains("--", StringComparison.Ordinal))
            .Split('/')[..2];
        var orphan = new BlobLocation(new(null, "documents"), $"{folder[0]}/{folder[1]}--renamed/{Guid.NewGuid()}");
        await app.Store.WriteAsync(orphan, Stream.Null, Token);

        await app.CleanUpAsync();
        app.Time.Advance(TimeSpan.FromDays(7));
        await app.CleanUpAsync();

        Assert.DoesNotContain(orphan, app.Store.Blobs.Keys);
        Assert.Equal(3, app.BlobsIn("documents").Count());
    }

    [Fact]
    public async Task A_renamed_variant_of_a_deleted_file_goes_with_the_cleanup()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var (eventId, fileId) = await app.CreateEventWithPhotoAsync(client, ResizingAnImage.Webp(64, 32));
        var original = app.BlobsIn("documents").First(key => !key.Contains("--", StringComparison.Ordinal)).Split('/');
        var renamed = new BlobLocation(new(null, "documents"), $"{original[0]}/{original[1]}--renamed/{fileId}");
        await app.Store.WriteAsync(renamed, Stream.Null, Token);

        using var deleted = await client.DeleteAsync(EventsApp.Url($"{eventId}"), Token);
        await app.RelayAsync();
        app.Time.Advance(TimeSpan.FromDays(7));
        await app.CleanUpAsync();

        Assert.Empty(app.BlobsIn("documents"));
    }

    [Fact]
    public async Task The_cleanup_keeps_variants_in_a_folder_no_registered_upload_uses()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var (_, _) = await app.CreateEventWithPhotoAsync(client, ResizingAnImage.Webp(64, 32));
        var folder = app.BlobsIn("documents").First(key => !key.Contains("--", StringComparison.Ordinal))
            .Split('/')[..2];
        await app.ExecuteAsync("UPDATE events.Files SET Folder = 'retired'");
        var foreign = new BlobLocation(new(null, "documents"), $"{folder[0]}/retired--thumbnail/{Guid.NewGuid()}");
        await app.Store.WriteAsync(foreign, Stream.Null, Token);

        app.Time.Advance(TimeSpan.FromDays(7));
        await app.CleanUpAsync();

        Assert.Contains(foreign, app.Store.Blobs.Keys);
    }
}
