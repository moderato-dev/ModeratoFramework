using Moderato.EntityFrameworkCore.Files.Tests.Fixtures;
using Moderato.Files;

namespace Moderato.EntityFrameworkCore.Files.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class DeletingFiles(
    FilesDatabase database
) : IClassFixture<FilesDatabase>
{
    private static readonly BlobContainer Documents = new(null, "documents");
    private static readonly BlobContainer Uploads = new(null, "uploads");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_files_go_with_their_owner(bool isCentral)
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, isCentral);
        using var client = app.CreateClient();
        var eventId = await app.CreateEventWithFileAsync(client);
        var kept = await app.CreateEventWithFileAsync(client, "%PDF-kept");
        var count = await app.CountRecordsAsync();

        using var response = await client.DeleteAsync(EventsApp.Url($"{eventId}"), Token);
        await app.RelayAsync();

        response.EnsureSuccessStatusCode();
        Assert.Equal(count - 1, await app.CountRecordsAsync());
        Assert.Single(app.BlobsIn("documents"));
        Assert.Contains(app.Audit, record => record.ScopeKey == "audit.files.deleted");
        using var other = await client.GetAsync(EventsApp.Url($"{kept}/floorplan"), Token);
        Assert.Equal("%PDF-kept", await other.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task An_app_can_choose_to_keep_them()
    {
        await using var app = await EventsApp.StartAsync(
            database.ConnectionString,
            settings: ("Test:KeepFiles", "True"));
        using var client = app.CreateClient();
        var eventId = await app.CreateEventWithFileAsync(client);

        using var response = await client.DeleteAsync(EventsApp.Url($"{eventId}"), Token);
        await app.RelayAsync();

        Assert.Single(app.BlobsIn("documents"));
    }

    [Fact]
    public async Task One_file_can_be_removed_from_its_owner()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var eventId = await app.CreateEventWithFileAsync(client);

        using var response = await client.DeleteAsync(EventsApp.Url($"{eventId}/floorplan"), Token);
        await app.RelayAsync();

        Assert.Empty(app.BlobsIn("documents"));
    }

    [Fact]
    public async Task The_cleanup_deletes_a_file_no_action_picked_up_in_time()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        await app.ExecuteAsync("DELETE FROM events.Files");
        using var otherTenant = app.CreateClient(TestTenants.Globex);
        await EventsApp.UploadAsync(client);
        await EventsApp.UploadAsync(otherTenant);

        app.Time.Advance(TimeSpan.FromHours(23));
        var early = await app.CleanUpAsync();
        app.Time.Advance(TimeSpan.FromHours(1));
        var inTime = await app.CleanUpAsync();

        Assert.Equal(0, early.NotPickedUp);
        Assert.Equal(2, inTime.NotPickedUp);
        Assert.Empty(app.Store.Blobs);
    }

    [Fact]
    public async Task Evidence_of_malware_stays_for_its_retention()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        await app.ExecuteAsync("DELETE FROM events.Files");
        await EventsApp.UploadAsync(client);
        app.Scanner.Answer(new ScanThreat("Eicar"));
        await app.ScanAsync();
        await app.Store.WriteAsync(
            new(new(null, "quarantine"), $"{TestTenants.Acme}/floorplans/{Guid.NewGuid()}"),
            Stream.Null,
            Token);

        app.Time.Advance(TimeSpan.FromDays(29));
        var early = await app.CleanUpAsync();
        var kept = app.BlobsIn("quarantine").Count();
        app.Time.Advance(TimeSpan.FromDays(1));
        var late = await app.CleanUpAsync();

        Assert.Equal(new FileCleanupResult(0, 1, 0, 0), early);
        Assert.Equal(1, kept);
        Assert.Equal(new FileCleanupResult(0, 0, 0, 1), late);
        Assert.Empty(app.Store.Blobs);
        Assert.Equal(0, await app.CountRecordsAsync());
    }

    [Fact]
    public async Task The_cleanup_deletes_content_without_a_record_after_the_retention()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        await app.ExecuteAsync("DELETE FROM events.Files");
        await app.CreateEventWithFileAsync(client);
        foreach (var container in new[] { Documents, Uploads })
        {
            await app.Store.WriteAsync(
                new(container, $"{TestTenants.Acme}/floorplans/{Guid.NewGuid()}"),
                Stream.Null,
                Token);
        }

        var elsewhere = new BlobLocation(Documents, $"{TestTenants.Acme}/contracts/{Guid.NewGuid()}");
        await app.Store.WriteAsync(elsewhere, Stream.Null, Token);

        var early = await app.CleanUpAsync();
        app.Time.Advance(TimeSpan.FromDays(7));
        var late = await app.CleanUpAsync();

        Assert.Equal(0, early.ContentWithoutRecord);
        Assert.Equal(2, late.ContentWithoutRecord);
        Assert.Equal(0, late.RecordsWithoutContent);
        Assert.Equal(2, app.Store.Blobs.Count);
        Assert.Contains(elsewhere, app.Store.Blobs.Keys);
    }

    [Fact]
    public async Task The_cleanup_deletes_a_record_only_when_its_content_stays_away()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        await app.ExecuteAsync("DELETE FROM events.Files");
        await app.CreateEventWithFileAsync(client);
        var blob = Assert.Single(app.Store.Blobs);
        app.Time.Advance(TimeSpan.FromMinutes(1));

        app.Store.Blobs.Clear();
        await app.CleanUpAsync();
        app.Store.Blobs.Add(blob.Key, blob.Value);
        app.Time.Advance(TimeSpan.FromDays(7));
        var restored = await app.CleanUpAsync();
        app.Store.Blobs.Clear();
        var missing = await app.CleanUpAsync();
        app.Time.Advance(TimeSpan.FromDays(7));
        var gone = await app.CleanUpAsync();

        Assert.Equal(
            (0, 0, 1),
            (restored.RecordsWithoutContent, missing.RecordsWithoutContent, gone.RecordsWithoutContent));
    }
}
