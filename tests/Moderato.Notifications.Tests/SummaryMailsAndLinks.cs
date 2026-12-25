using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Tests;

public sealed class SummaryMailsAndLinks
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    private static async Task<(Harness H, RecordingDigestSender Sender, NotificationDigestRunner Runner)> Waiting(
        int count, bool hasFirstRead = false)
    {
        var h = new Harness();
        h.Preferences.Choose("tickets.assigned", NotificationFrequency.Daily);
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
        {
            var queued = Harness.Queued(new TicketAssigned($"T-{i}", "7"));
            ids.Add(queued.Id);
            await h.Dispatcher.DispatchAsync(queued, CancellationToken.None);
        }

        if (hasFirstRead)
            h.Digests.Read.Add(ids[0]);

        var sender = new RecordingDigestSender();
        return (h, sender, new NotificationDigestRunner(
            h.Digests, sender, h.Users, NullLogger<NotificationDigestRunner>.Instance));
    }

    [Fact]
    public void A_daily_summary_is_due_at_eight_local_time_and_a_weekly_one_on_monday()
    {
        var eightLocal = new DateTimeOffset(2026, 12, 25, 7, 0, 0, TimeSpan.Zero);

        Assert.True(NotificationDigestRunner.IsDue(NotificationFrequency.Daily, eightLocal, Brussels));
        Assert.False(NotificationDigestRunner.IsDue(NotificationFrequency.Daily, eightLocal.AddHours(1), Brussels));
        Assert.False(NotificationDigestRunner.IsDue(NotificationFrequency.Weekly, eightLocal, Brussels));
        Assert.True(NotificationDigestRunner.IsDue(NotificationFrequency.Weekly, eightLocal.AddDays(3), Brussels));
        Assert.False(NotificationDigestRunner.IsDue(NotificationFrequency.Now, eightLocal, Brussels));
    }

    [Fact]
    public void An_own_schedule_runs_on_its_days_only()
    {
        var monAndThu = NotificationFrequency.Schedule(8, DayOfWeek.Monday, DayOfWeek.Thursday);
        var friday = new DateTimeOffset(2026, 12, 25, 7, 0, 0, TimeSpan.Zero);

        Assert.False(NotificationDigestRunner.IsDue(monAndThu, friday, Brussels));
        Assert.True(NotificationDigestRunner.IsDue(monAndThu, friday.AddDays(-1), Brussels));
    }

    [Fact]
    public async Task One_summary_mail_bundles_the_waiting_notifications_and_empties_the_store()
    {
        var (h, sender, runner) = await Waiting(3);

        var count = await runner.RunAsync(Harness.Now, CancellationToken.None);

        Assert.Equal(1, count);
        var digest = Assert.Single(sender.Sent);
        Assert.Equal(3, digest.Groups.Single().Count());
        Assert.Empty(h.Digests.Items);
    }

    [Fact]
    public async Task A_summary_skips_what_the_user_already_read_and_sends_nothing_when_all_is_read()
    {
        var (h, sender, runner) = await Waiting(2, hasFirstRead: true);
        await runner.RunAsync(Harness.Now, CancellationToken.None);
        Assert.Single(sender.Sent.Single().Groups.Single());

        h.Digests.Read.UnionWith(h.Digests.Items.Select(i => i.Delivery.Id));
        Assert.Equal(0, await runner.RunAsync(Harness.Now, CancellationToken.None));
    }

    [Fact]
    public async Task Nothing_is_sent_outside_the_hour_of_the_schedule()
    {
        var (_, sender, runner) = await Waiting(1);

        await runner.RunAsync(Harness.Now.AddHours(2), CancellationToken.None);

        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task A_required_type_gets_no_unsubscribe_token()
    {
        var h = new Harness();

        var none = await h.Links.UnsubscribeTokenAsync("identity.password-changed", "u1", null, CancellationToken.None);
        Assert.Null(none);
        Assert.NotNull(await h.Links.UnsubscribeTokenAsync("tickets.assigned", "u1", null, CancellationToken.None));
    }

    [Fact]
    public async Task One_click_unsubscribe_switches_off_mail_of_this_type_only_by_default()
    {
        var h = new Harness();
        var token = (await h.Links.UnsubscribeTokenAsync("tickets.assigned", "u1", null, CancellationToken.None))!;

        Assert.True(await h.Links.UnsubscribeAsync(token, CancellationToken.None));

        Assert.Equal(NotificationFrequency.Off, h.Preferences.Saved[("u1", null, "tickets.assigned")].MailFrequency);
        Assert.False(h.Preferences.Saved.ContainsKey(("u1", null, "identity.password-changed")));
    }

    [Fact]
    public async Task One_click_unsubscribe_of_a_wrong_token_does_nothing()
    {
        var h = new Harness();

        Assert.False(await h.Links.UnsubscribeAsync("unsubscribe~u1|nope.nope", CancellationToken.None));
        Assert.False(await h.Links.UnsubscribeAsync("garbage", CancellationToken.None));
        Assert.Empty(h.Preferences.Saved);
    }

    [Fact]
    public void Only_an_action_the_app_allows_to_run_directly_gets_a_token_and_it_reads_back()
    {
        var h = new Harness();
        var id = Guid.NewGuid();

        Assert.Null(h.Links.ActionToken(new("u1", id, "tickets.assigned", "open")));
        var token = h.Links.ActionToken(new("u1", id, "tickets.assigned", "read"))!;

        Assert.Equal(new NotificationActionClaim("u1", id, "tickets.assigned", "read"), h.Links.ReadAction(token));
        Assert.Null(h.Links.ReadAction("action~broken"));
    }

    [Fact]
    public async Task A_user_in_two_tenants_gets_one_summary_per_tenant_and_never_a_mixed_one()
    {
        var h = new Harness();
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        foreach (var tenant in new[] { a, b })
        {
            h.Preferences.ChooseIn(tenant, "tickets.assigned", NotificationFrequency.Daily);
            await h.Dispatcher.DispatchAsync(
                Harness.Queued(new TicketAssigned("T", "7"), tenantId: tenant), CancellationToken.None);
        }

        var sender = new RecordingDigestSender();
        var runner = new NotificationDigestRunner(
            h.Digests, sender, h.Users, NullLogger<NotificationDigestRunner>.Instance);
        await runner.RunAsync(Harness.Now, CancellationToken.None);

        Assert.Equal(new Guid?[] { a, b }.Order(), sender.Sent.Select(d => d.TenantId).Order());
        Assert.All(sender.Sent, d => Assert.Single(d.Groups.Single()));
    }

    [Fact]
    public async Task A_summary_skips_what_another_place_such_as_the_inbox_reports_as_read()
    {
        var (h, sender, _) = await Waiting(2);
        var readInInbox = (await h.Digests.PendingAsync(CancellationToken.None))[0].Delivery.Id;
        var runner = new NotificationDigestRunner(
            h.Digests, sender, h.Users, NullLogger<NotificationDigestRunner>.Instance,
            [new ReadElsewhere(readInInbox)]);

        await runner.RunAsync(Harness.Now, CancellationToken.None);

        Assert.Single(sender.Sent.Single().Groups.Single());
    }

    private sealed class ReadElsewhere(
        Guid id
    ) : INotificationReadState
    {
        public Task<bool> IsReadAsync(Guid notificationId, CancellationToken cancellationToken) =>
            Task.FromResult(notificationId == id);
    }

    [Fact]
    public async Task A_failing_summary_does_not_stop_the_others_and_its_items_stay() =>
        await FailingSummaryLeavesTheOthers(hasTimeout: false);

    [Fact]
    public async Task A_summary_that_times_out_does_not_stop_the_others_either() =>
        await FailingSummaryLeavesTheOthers(hasTimeout: true);

    private static async Task FailingSummaryLeavesTheOthers(bool hasTimeout)
    {
        var h = new Harness();
        h.Users.Known["u2"] = new("nl", "Europe/Brussels");
        foreach (var user in new[] { "u1", "u2" })
        {
            h.Preferences.Saved[(user, null, "tickets.assigned")] = new(
                "tickets.assigned", new Dictionary<string, bool>(), NotificationFrequency.Daily);
            var queued = Harness.Queued(new TicketAssigned("T", "7"), user);
            await h.Dispatcher.DispatchAsync(queued, CancellationToken.None);
        }

        var sender = new RecordingDigestSender { FailFor = "u1", HasTimeout = hasTimeout };
        var runner = new NotificationDigestRunner(
            h.Digests, sender, h.Users, NullLogger<NotificationDigestRunner>.Instance);
        var count = await runner.RunAsync(Harness.Now, CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Equal("u2", Assert.Single(sender.Sent).UserId);
        Assert.Equal("u1", Assert.Single(h.Digests.Items).Delivery.UserId);
    }

    [Fact]
    public async Task One_click_unsubscribe_works_for_a_user_id_with_a_pipe_and_for_the_tenant_of_the_mail()
    {
        var h = new Harness();
        var tenant = Guid.NewGuid();
        var token = await h.Links.UnsubscribeTokenAsync(
            "tickets.assigned", "auth0|123", tenant, CancellationToken.None);

        Assert.True(await h.Links.UnsubscribeAsync(token!, CancellationToken.None));

        var saved = Assert.Single(h.Preferences.Saved);
        Assert.Equal(("auth0|123", tenant, "tickets.assigned"), saved.Key);
        Assert.Equal(NotificationFrequency.Off, saved.Value.MailFrequency);
    }

    [Fact]
    public void A_direct_action_link_reads_back_for_a_user_id_with_a_pipe()
    {
        var h = new Harness();
        var id = Guid.NewGuid();

        var token = h.Links.ActionToken(new("auth0|123", id, "tickets.assigned", "read"))!;

        Assert.Equal(new("auth0|123", id, "tickets.assigned", "read"), h.Links.ReadAction(token));
    }
}
