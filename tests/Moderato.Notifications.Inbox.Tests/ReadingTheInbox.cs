using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Inbox.Tests;

public sealed class ReadingTheInbox
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid();

    private readonly InMemoryNotificationInboxStore _store = new();
    private readonly InboxService _service;

    public ReadingTheInbox() =>
        _service = new InboxService(
            _store,
            Options.Create(new InboxOptions
            {
                PollInterval = TimeSpan.FromSeconds(30),
                Retention = TimeSpan.FromDays(90),
            }),
            new FixedTime(Now));

    private Task Send(string user, Guid? tenant, int ageMinutes = 0, Guid? id = null) =>
        new InboxChannel(_store).SendAsync(
            new NotificationDelivery(
                id ?? Guid.NewGuid(), "tickets.assigned", user, NotificationChannels.Inbox, "en", "Title", "Body",
                Now.AddMinutes(-ageMinutes))
            { TenantId = tenant },
            CancellationToken.None);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_bell_counts_unread_items_and_the_list_shows_them_newest_first(bool hasTenants)
    {
        Guid? tenant = hasTenants ? Tenant : null;
        await Send("u1", tenant, 10);
        await Send("u1", tenant, 1);
        await Send("u2", tenant);

        var state = await _service.GetStateAsync("u1", tenant, CancellationToken.None);
        var page = await _service.ListAsync("u1", tenant, false, 0, 20, CancellationToken.None);

        Assert.Equal(2, state.UnreadCount);
        Assert.Equal(30, state.PollIntervalSeconds);
        Assert.Equal([Now.AddMinutes(-1), Now.AddMinutes(-10)], page.Items.Select(i => i.CreatedAt));
        Assert.False(page.HasMore);
    }

    [Fact]
    public async Task One_item_is_read_by_its_owner_in_the_open_tenant_only_also_when_archived()
    {
        var id = Guid.NewGuid();
        await Send("u1", Tenant, id: id);
        await _service.ArchiveAsync("u1", Tenant, id, CancellationToken.None);

        Assert.NotNull(await _service.GetAsync("u1", Tenant, id, CancellationToken.None));
        Assert.Null(await _service.GetAsync("u2", Tenant, id, CancellationToken.None));
        Assert.Null(await _service.GetAsync("u1", null, id, CancellationToken.None));
    }

    [Fact]
    public async Task A_page_says_whether_more_follow()
    {
        for (var i = 0; i < 3; i++)
            await Send("u1", null, i);

        var page = await _service.ListAsync("u1", null, false, 0, 2, CancellationToken.None);

        Assert.Equal(2, page.Items.Count);
        Assert.True(page.HasMore);
    }

    [Fact]
    public async Task The_bell_and_the_list_show_only_the_open_tenant()
    {
        await Send("u1", Tenant);
        await Send("u1", Guid.NewGuid());
        await Send("u1", null);

        Assert.Equal(1, (await _service.GetStateAsync("u1", Tenant, CancellationToken.None)).UnreadCount);
        Assert.Single((await _service.ListAsync("u1", Tenant, false, 0, 20, CancellationToken.None)).Items);
    }

    [Fact]
    public async Task Reading_keeps_when_and_on_which_device_and_a_second_device_changes_nothing()
    {
        var id = Guid.NewGuid();
        await Send("u1", null, id: id);

        Assert.True(await _service.MarkReadAsync("u1", null, id, "phone", CancellationToken.None));
        Assert.True(await _service.MarkReadAsync("u1", null, id, "laptop", CancellationToken.None));

        var item = (await _service.ListAsync("u1", null, false, 0, 20, CancellationToken.None)).Items.Single();
        Assert.Equal((Now, "phone"), (item.ReadAt, item.ReadOnDevice));
        Assert.Equal(0, (await _service.GetStateAsync("u1", null, CancellationToken.None)).UnreadCount);
    }

    [Fact]
    public async Task Nobody_reads_or_archives_the_item_of_someone_else()
    {
        var id = Guid.NewGuid();
        await Send("u1", Tenant, id: id);

        Assert.False(await _service.MarkReadAsync("u2", Tenant, id, "phone", CancellationToken.None));
        Assert.False(await _service.MarkReadAsync("u1", null, id, "phone", CancellationToken.None));
        Assert.False(await _service.ArchiveAsync("u2", Tenant, id, CancellationToken.None));
        Assert.Equal(1, (await _service.GetStateAsync("u1", Tenant, CancellationToken.None)).UnreadCount);
    }

    [Fact]
    public async Task Mark_all_read_changes_only_the_inbox_of_that_user_and_tenant()
    {
        await Send("u1", Tenant);
        await Send("u1", Tenant);
        await Send("u1", null);
        await Send("u2", Tenant);

        var changed = await _service.MarkAllReadAsync("u1", Tenant, "phone", CancellationToken.None);

        Assert.Equal(2, changed);
        Assert.Equal(0, (await _service.GetStateAsync("u1", Tenant, CancellationToken.None)).UnreadCount);
        Assert.Equal(1, (await _service.GetStateAsync("u1", null, CancellationToken.None)).UnreadCount);
        Assert.Equal(1, (await _service.GetStateAsync("u2", Tenant, CancellationToken.None)).UnreadCount);
    }

    [Fact]
    public async Task An_archived_item_leaves_the_inbox_and_the_count_and_shows_in_the_archive()
    {
        var id = Guid.NewGuid();
        await Send("u1", null, id: id);

        await _service.ArchiveAsync("u1", null, id, CancellationToken.None);

        Assert.Empty((await _service.ListAsync("u1", null, false, 0, 20, CancellationToken.None)).Items);
        Assert.Equal(id, (await _service.ListAsync("u1", null, true, 0, 20, CancellationToken.None)).Items.Single().Id);
        Assert.Equal(0, (await _service.GetStateAsync("u1", null, CancellationToken.None)).UnreadCount);
    }

    [Fact]
    public async Task A_send_that_is_retried_adds_the_notification_once()
    {
        var id = Guid.NewGuid();
        await Send("u1", null, id: id);
        await Send("u1", null, id: id);

        Assert.Single((await _service.ListAsync("u1", null, false, 0, 20, CancellationToken.None)).Items);
    }

    [Fact]
    public async Task Retention_deletes_what_is_older_than_the_setting_read_or_not()
    {
        await Send("u1", null, ageMinutes: 91 * 24 * 60);
        await Send("u1", null, ageMinutes: 89 * 24 * 60);
        var retention = new InboxRetention(
            _store,
            Options.Create(new InboxOptions
            {
                PollInterval = TimeSpan.FromSeconds(30),
                Retention = TimeSpan.FromDays(90),
            }));

        Assert.Equal(1, await retention.RunAsync(Now, CancellationToken.None));
        Assert.Single((await _service.ListAsync("u1", null, false, 0, 20, CancellationToken.None)).Items);
    }

    [Fact]
    public async Task The_summary_mail_sees_an_item_read_or_archived_in_the_inbox_as_read()
    {
        var (read, archived, unread) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        foreach (var id in new[] { read, archived, unread })
            await Send("u1", null, id: id);
        await _service.MarkReadAsync("u1", null, read, "phone", CancellationToken.None);
        await _service.ArchiveAsync("u1", null, archived, CancellationToken.None);
        var added = new ServiceCollection().AddSingleton<INotificationInboxStore>(_store);
        var services = added.AddModeratoNotificationInbox(o =>
        {
            o.PollInterval = TimeSpan.FromSeconds(30);
            o.Retention = TimeSpan.FromDays(90);
        }).BuildServiceProvider();
        var state = services.CreateScope().ServiceProvider.GetServices<INotificationReadState>().Single();

        Assert.True(await state.IsReadAsync(read, CancellationToken.None));
        Assert.True(await state.IsReadAsync(archived, CancellationToken.None));
        Assert.False(await state.IsReadAsync(unread, CancellationToken.None));
        Assert.False(await state.IsReadAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Theory]
    [InlineData(null, 90, "PollInterval")]
    [InlineData(30, null, "Retention")]
    [InlineData(1, 90, "PollInterval")]
    public void The_app_must_choose_both_the_poll_interval_and_the_retention(int? seconds, int? days, string named)
    {
        var added = new ServiceCollection().AddSingleton<INotificationInboxStore>(_store);
        var services = added.AddModeratoNotificationInbox(o =>
        {
            o.PollInterval = seconds is null ? null : TimeSpan.FromSeconds(seconds.Value);
            o.Retention = days is null ? null : TimeSpan.FromDays(days.Value);
        }).BuildServiceProvider();

        var options = services.GetRequiredService<IOptions<InboxOptions>>();
        var failure = Assert.Throws<OptionsValidationException>(() => _ = options.Value);

        Assert.Contains(named, failure.Message, StringComparison.Ordinal);
    }

    private sealed class FixedTime(
        DateTimeOffset now
    ) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
