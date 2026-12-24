using System.Net;
using Moderato.EntityFrameworkCore.Files.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Files.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class PickingUpAFile(
    FilesDatabase database
) : IClassFixture<FilesDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_action_gets_the_file_and_the_zone_is_empty(bool isCentral)
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString, isCentral);
        using var client = app.CreateClient();

        var eventId = await app.CreateEventWithFileAsync(client);

        Assert.Empty(app.BlobsIn("uploads"));
        Assert.Single(app.BlobsIn("documents"));
        Assert.Contains(app.Audit, record => record.ScopeKey == "audit.files.picked-up" && record.EntityType == "file");
        using var response = await client.GetAsync(EventsApp.Url($"{eventId}/floorplan"), Token);
        Assert.Equal("floorplan", await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task A_file_without_a_clean_verdict_cannot_be_used()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client);

        using var response = await client.PostAsync(EventsApp.Url($"?floorplanId={fileId}"), null, Token);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("files.not-clean", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_file_of_another_user_tenant_or_owner_is_unknown()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client);
        await app.MarkCleanAsync(fileId);
        using var colleague = app.CreateClient(userId: "user-2");
        using var otherTenant = app.CreateClient(TestTenants.Globex);

        using var byColleague = await colleague.PostAsync(EventsApp.Url($"?floorplanId={fileId}"), null, Token);
        using var byTenant = await otherTenant.PostAsync(EventsApp.Url($"?floorplanId={fileId}"), null, Token);
        using var first = await client.PostAsync(EventsApp.Url($"?floorplanId={fileId}"), null, Token);
        await app.RelayAsync();
        using var second = await client.PostAsync(EventsApp.Url($"?floorplanId={fileId}"), null, Token);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.All([byColleague, byTenant, second], response =>
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode));
    }

    [Fact]
    public async Task Content_that_changed_after_the_scan_never_leaves_the_zone()
    {
        await using var app = await EventsApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient();
        var fileId = await EventsApp.UploadAsync(client);
        await app.MarkCleanAsync(fileId);
        var zone = app.Store.Blobs.Keys.Single();
        app.Store.Blobs[zone] = "malware!!"u8.ToArray();

        using var response = await client.PostAsync(EventsApp.Url($"?floorplanId={fileId}"), null, Token);
        await app.RelayAsync();

        Assert.Empty(app.BlobsIn("documents"));
    }
}
