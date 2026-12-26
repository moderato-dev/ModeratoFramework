using System.Net;
using Microsoft.AspNetCore.Mvc;
using Moderato.Files.Abstractions;
using Moderato.Files.AspNetCore;
using Moderato.Files.EntityFrameworkCore.Tests.Fixtures;

namespace Moderato.Files.EntityFrameworkCore.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class UploadingAFile(
    FilesDatabase database
) : IClassFixture<FilesDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_content_goes_to_the_upload_zone_and_waits_for_the_scan(bool isCentral)
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, isCentral);
        using var client = app.CreateClient();

        var started = await EventsApp.StartUploadAsync(client, "plan.pdf", 9);
        using var response = await EventsApp.SendContentAsync(client, started.FileId, "%PDF-plan");

        Assert.Null(started.Location);
        var file = await response.Content.ReadFromJsonAsync<FileUploadResponse>(EventsApp.Json, Token);
        Assert.Equal(
            new FileUploadResponse(started.FileId, "plan.pdf", 9, FileState.Scanning, HasPreview: false),
            file);
        Assert.Equal([$"{TestTenants.Acme}/floorplans/{started.FileId}"], app.BlobsIn("uploads"));
        Assert.Empty(app.BlobsIn("documents"));
        await app.RelayAsync();
        Assert.Contains(app.Audit, record => record.ScopeKey == "audit.files.uploaded" && record.UserId == "user-1");
    }

    [Theory]
    [InlineData("plan.exe", 9, "files.type-not-allowed")]
    [InlineData("plan.png", 9, "files.type-not-allowed")]
    [InlineData("plan", 9, "files.type-not-allowed")]
    [InlineData("plan.pdf", 1025, "files.too-large")]
    [InlineData("plan.pdf", 0, "files.empty")]
    [InlineData("../plan.pdf", 9, "files.name-invalid")]
    [InlineData(" ", 9, "files.name-invalid")]
    public async Task A_file_the_action_or_the_host_does_not_accept_is_refused_before_it_is_sent(
        string fileName,
        long size,
        string code)
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();

        using var response = await client.PostAsJsonAsync(
            EventsApp.Url("floorplan/upload"),
            new StartFileUploadRequest(fileName, size),
            Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(code, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_limit_of_the_host_is_the_ceiling_of_a_larger_action()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();

        using var response = await client.PostAsJsonAsync(
            EventsApp.Url("recording/upload"),
            new StartFileUploadRequest("concert.mp4", 1_000_001),
            Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Token);
        Assert.Matches("1.?000.?001 bytes, at most 1.?000.?000", problem!.Detail);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("much longer than it said")]
    public async Task Content_of_another_size_than_announced_is_refused(string text)
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var started = await EventsApp.StartUploadAsync(client, "plan.pdf", 9);

        using var chunked = new HttpRequestMessage(
            HttpMethod.Put,
            EventsApp.Url($"floorplan/upload/{started.FileId}/content"));
        chunked.Content = new StringContent(text);
        chunked.Content.Headers.ContentLength = null;
        chunked.Headers.TransferEncodingChunked = true;
        using var response = await client.SendAsync(chunked, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(app.BlobsIn("uploads"));
    }

    [Fact]
    public async Task A_renamed_file_is_refused_when_its_content_arrives()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var started = await EventsApp.StartUploadAsync(client, "plan.pdf", 9);

        using var response = await EventsApp.SendContentAsync(client, started.FileId, "PK\u0003\u0004-plan");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "files.content-mismatch",
            await response.Content.ReadAsStringAsync(Token),
            StringComparison.Ordinal);
        Assert.Empty(app.Store.Blobs);
    }

    [Fact]
    public async Task A_second_upload_that_was_already_running_never_replaces_the_accepted_content()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var started = await EventsApp.StartUploadAsync(client, "plan.pdf", 9);
        var first = HttpStatusCode.Unused;
        app.Store.OnceWhileWriting = async () =>
        {
            using var response = await EventsApp.SendContentAsync(client, started.FileId, "%PDF-plan");
            first = response.StatusCode;
        };

        using var refused = await EventsApp.SendContentAsync(client, started.FileId, "%PDF-othr");

        Assert.Equal(HttpStatusCode.OK, first);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("%PDF-plan"u8.ToArray(), app.Store.Blobs.Values.Single());
    }

    [Fact]
    public async Task Refused_content_ends_the_upload()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var started = await EventsApp.StartUploadAsync(client, "plan.pdf", 9);
        using var refused = await EventsApp.SendContentAsync(client, started.FileId, "PK\u0003\u0004-plan");

        using var again = await EventsApp.SendContentAsync(client, started.FileId, "%PDF-plan");

        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Empty(app.Store.Blobs);
    }

    [Fact]
    public async Task Only_the_uploader_sees_and_fills_an_upload()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        using var colleague = app.CreateClient(userId: "user-2");
        using var otherTenant = app.CreateClient(TestTenants.Globex);
        var started = await EventsApp.StartUploadAsync(client, "plan.pdf", 9);
        var progress = EventsApp.Url($"floorplan/upload/{started.FileId}");

        foreach (var other in new[] { colleague, otherTenant })
        {
            using var content = await EventsApp.SendContentAsync(other, started.FileId, "%PDF-plan");
            using var found = await other.GetAsync(progress, Token);
            Assert.Equal(HttpStatusCode.NotFound, content.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, found.StatusCode);
        }

        var file = await client.GetFromJsonAsync<FileUploadResponse>(progress, EventsApp.Json, Token);
        Assert.Equal(FileState.Pending, file!.State);
    }

    [Fact]
    public async Task An_upload_accepts_content_once_and_not_after_it_expired()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client);
        var late = await EventsApp.StartUploadAsync(client, "plan.pdf", 9);

        using var again = await EventsApp.SendContentAsync(client, fileId, "%PDF-othr");
        app.Time.Advance(TimeSpan.FromHours(1));
        using var expired = await EventsApp.SendContentAsync(client, late.FileId, "%PDF-plan");

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
    }

    [Fact]
    public async Task A_large_file_goes_straight_to_the_storage_and_is_checked_afterwards()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var started = await EventsApp.StartUploadAsync(client, "concert.mp4", 7, "recording");
        var complete = EventsApp.Url($"recording/upload/{started.FileId}/complete");

        using var tooEarly = await client.PostAsync(complete, null, Token);
        await app.Store.WriteAsync(
            new(new(null, "uploads"), $"{TestTenants.Acme}/recordings/{started.FileId}"),
            new MemoryStream("concert"u8.ToArray()),
            Token);
        using var completed = await client.PostAsync(complete, null, Token);

        Assert.StartsWith("https://storage.example/uploads/", started.Location!.AbsoluteUri, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);
        var file = await completed.Content.ReadFromJsonAsync<FileUploadResponse>(EventsApp.Json, Token);
        Assert.Equal(FileState.Scanning, file!.State);
    }

    [Fact]
    public async Task A_storage_without_links_falls_back_to_the_app()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, hasLinks: false);
        using var client = app.CreateClient();

        var started = await EventsApp.StartUploadAsync(client, "concert.mp4", 7, "recording");

        Assert.Null(started.Location);
    }
}
