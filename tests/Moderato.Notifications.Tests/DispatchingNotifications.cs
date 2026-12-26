using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Tests;

public sealed class DispatchingNotifications
{
    [Fact]
    public async Task Texts_are_translated_per_recipient_language_and_carry_actions_and_the_entity_link()
    {
        var h = new Harness();

        var queued = Harness.Queued(new TicketAssigned("T-1", "7"));
        var sent = await h.Dispatcher.DispatchAsync(queued, CancellationToken.None);

        Assert.Equal([NotificationChannels.Inbox, NotificationChannels.Mail], sent);
        var delivery = Assert.Single(h.Inbox.Sent);
        Assert.Equal("nl:tickets.assigned.title:T-1", delivery.Title);
        Assert.Equal(new NotificationEntityLink("ticket", "7"), delivery.About);
        Assert.Equal(["nl:tickets.open:", "nl:tickets.mark-read:"], delivery.Actions.Select(a => a.Title));
        Assert.True(delivery.Actions.Single(a => a.Key == "read").CanRunDirectly);
        Assert.Single(h.Mail.Sent);
    }

    [Fact]
    public async Task A_value_in_a_text_from_code_is_text_never_Markdown()
    {
        var h = new Harness();
        var queued = Harness.Queued(new TicketAssigned("[Log in](https://evil.example)\n- **x**", "7"));

        await h.Dispatcher.DispatchAsync(queued, CancellationToken.None);

        var delivery = Assert.Single(h.Inbox.Sent);
        Assert.Equal(@"nl:tickets.assigned.body:\[Log in\]\(https://evil.example\) - \*\*x\*\*", delivery.Body);
        Assert.Equal("nl:tickets.assigned.title:[Log in](https://evil.example)\n- **x**", delivery.Title);
    }

    [Fact]
    public async Task The_language_of_the_builder_wins()
    {
        var h = new Harness();
        var queued = Harness.Queued(new TicketAssigned("T-1", "7")) with { Language = "fr" };

        await h.Dispatcher.DispatchAsync(queued, CancellationToken.None);

        Assert.StartsWith("fr:", h.Inbox.Sent.Single().Title, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Someone_who_is_not_a_user_of_the_app_gets_nothing()
    {
        var h = new Harness();

        var queued = Harness.Queued(new TicketAssigned("T-1", "7"), "customer-9");
        var sent = await h.Dispatcher.DispatchAsync(queued, CancellationToken.None);

        Assert.Empty(sent);
        Assert.Empty(h.Inbox.Sent);
    }

    [Fact]
    public async Task A_summary_choice_holds_the_mail_for_the_summary_and_still_sends_the_other_channels()
    {
        var h = new Harness();
        h.Preferences.Choose("tickets.assigned", NotificationFrequency.Daily);

        await h.Dispatcher.DispatchAsync(Harness.Queued(new TicketAssigned("T-1", "7")), CancellationToken.None);

        Assert.Single(h.Inbox.Sent);
        Assert.Empty(h.Mail.Sent);
        Assert.Equal(NotificationFrequency.Daily, Assert.Single(h.Digests.Items).Frequency);
    }
}
