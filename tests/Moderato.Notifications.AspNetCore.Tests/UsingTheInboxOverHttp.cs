using System.Net;

namespace Moderato.Notifications.AspNetCore.Tests;

public sealed class UsingTheInboxOverHttp
{
    private static readonly Guid Tenant = Guid.NewGuid();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_bell_state_and_list_show_the_unread_count_and_the_items_of_the_open_tenant(bool hasTenants)
    {
        await using var app = await InboxApp.StartAsync();
        Guid? tenant = hasTenants ? Tenant : null;
        await app.Send("u1", tenant);
        await app.Send("u1", tenant);
        await app.Send("u1", Guid.NewGuid());

        var state = await app.Client.SendAsync(
            InboxApp.As("u1", HttpMethod.Get, "/api/notifications/state", tenant), Ct);
        var list = await app.Client.SendAsync(InboxApp.As("u1", HttpMethod.Get, "/api/notifications", tenant), Ct);

        var (count, seconds) = (await state.Content.ReadFromJsonAsync<StateBody>(Ct))!;
        Assert.Equal(2, count);
        Assert.Equal(45, seconds);
        Assert.Equal(2, (await list.Content.ReadFromJsonAsync<ListBody>(Ct))!.Items.Count);
    }

    [Fact]
    public async Task Reading_on_one_device_shows_as_read_on_the_other_with_when_and_where()
    {
        await using var app = await InboxApp.StartAsync();
        var id = Guid.NewGuid();
        await app.Send("u1", null, id);

        var read = await app.Client.SendAsync(
            InboxApp.As("u1", HttpMethod.Post, $"/api/notifications/{id}/read", body: new { device = "phone" }), Ct);
        var list = await app.Client.SendAsync(InboxApp.As("u1", HttpMethod.Get, "/api/notifications"), Ct);

        Assert.Equal(HttpStatusCode.NoContent, read.StatusCode);
        var item = (await list.Content.ReadFromJsonAsync<ListBody>(Ct))!.Items.Single();
        Assert.True(item.IsRead);
        Assert.Equal("phone", item.ReadOnDevice);
        Assert.NotNull(item.ReadAt);
    }

    [Fact]
    public async Task One_notification_opens_by_its_ID_for_its_owner_only()
    {
        await using var app = await InboxApp.StartAsync();
        var id = Guid.NewGuid();
        await app.Send("u1", null, id);

        var own = await app.Client.SendAsync(InboxApp.As("u1", HttpMethod.Get, $"/api/notifications/{id}"), Ct);
        var other = await app.Client.SendAsync(InboxApp.As("u2", HttpMethod.Get, $"/api/notifications/{id}"), Ct);

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(id, (await own.Content.ReadFromJsonAsync<ItemBody>(Ct))!.Id);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }

    [Fact]
    public async Task Mark_all_read_and_archive_work_and_an_unknown_notification_is_a_404_problem()
    {
        await using var app = await InboxApp.StartAsync();
        var id = Guid.NewGuid();
        await app.Send("u1", null, id);
        await app.Send("u1", null);

        var all = await app.Client.SendAsync(InboxApp.As("u1", HttpMethod.Post, "/api/notifications/read-all"), Ct);
        var archive = await app.Client.SendAsync(
            InboxApp.As("u1", HttpMethod.Post, $"/api/notifications/{id}/archive"), Ct);
        var archived = await app.Client.SendAsync(
            InboxApp.As("u1", HttpMethod.Get, "/api/notifications?archived=true"), Ct);
        var missing = await app.Client.SendAsync(
            InboxApp.As("u1", HttpMethod.Post, $"/api/notifications/{Guid.NewGuid()}/archive"), Ct);

        Assert.Equal(2, await all.Content.ReadFromJsonAsync<int>(Ct));
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);
        Assert.Equal(id, (await archived.Content.ReadFromJsonAsync<ListBody>(Ct))!.Items.Single().Id);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("notifications.not-found", (await missing.Content.ReadFromJsonAsync<CodeBody>(Ct))!.Code);
    }

    [Fact]
    public async Task Nobody_reads_the_notification_of_someone_else_and_anonymous_is_refused()
    {
        await using var app = await InboxApp.StartAsync();
        var id = Guid.NewGuid();
        await app.Send("u1", null, id);

        var other = await app.Client.SendAsync(InboxApp.As("u2", HttpMethod.Post, $"/api/notifications/{id}/read"), Ct);
        var anonymous = await app.Client.GetAsync(new Uri("/api/notifications/state", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    private sealed record StateBody(int UnreadCount, int PollIntervalSeconds);

    private sealed record ListBody(List<ItemBody> Items);

    private sealed record ItemBody(
        Guid Id,
        bool IsRead,
        string? ReadOnDevice,
        DateTimeOffset? ReadAt
    );

    private sealed record CodeBody(string Code);
}
