using System.Net;
using Moderato.Files.AspNetCore;
using Moderato.Files.EntityFrameworkCore.Tests.Fixtures;

namespace Moderato.Files.EntityFrameworkCore.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class PreviewingAnUpload(
    FilesDatabase database
) : IClassFixture<FilesDatabase>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1];

    private static readonly (string Key, string Value) PngAllowed =
        ("Moderato:Files:Uploads:AllowedExtensions:2", "png");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_uploader_sees_an_image_only_after_a_clean_scan()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, settings: PngAllowed);
        using var client = app.CreateClient();
        var fileId = await UploadPngAsync(client);

        using var beforeScan = await client.GetAsync(PreviewOf(fileId), Token);
        await app.ScanAsync();
        using var preview = await client.GetAsync(PreviewOf(fileId), Token);
        var progress = await client.GetFromJsonAsync<FileUploadResponse>(
            EventsApp.Url($"floorplan/upload/{fileId}"),
            EventsApp.Json,
            Token);

        Assert.Equal(HttpStatusCode.NotFound, beforeScan.StatusCode);
        Assert.Equal(Png, await preview.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal("image/png", preview.Content.Headers.ContentType?.MediaType);
        Assert.Null(preview.Content.Headers.ContentDisposition);
        Assert.Equal("nosniff", Assert.Single(preview.Headers.GetValues("X-Content-Type-Options")));
        Assert.True(preview.Headers.CacheControl?.NoStore);
        Assert.True(progress!.HasPreview);
    }

    [Fact]
    public async Task Nobody_else_sees_it()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, settings: PngAllowed);
        using var client = app.CreateClient();
        using var colleague = app.CreateClient(userId: "user-2");
        var fileId = await UploadPngAsync(client);
        await app.ScanAsync();

        using var response = await colleague.GetAsync(PreviewOf(fileId), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Another_file_than_an_image_has_no_preview()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client);
        await app.ScanAsync();

        using var response = await client.GetAsync(PreviewOf(fileId), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static Uri PreviewOf(Guid fileId) => EventsApp.Url($"floorplan/upload/{fileId}/preview");

    private static async Task<Guid> UploadPngAsync(HttpClient client)
    {
        var started = await EventsApp.StartUploadAsync(client, "plan.png", Png.Length);
        using var content = new ByteArrayContent(Png);
        using var response = await client.PutAsync(
            EventsApp.Url($"floorplan/upload/{started.FileId}/content"),
            content,
            Token);
        response.EnsureSuccessStatusCode();
        return started.FileId;
    }
}
