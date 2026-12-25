using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Tests;

public sealed class RoutingNotifications
{
    private static Task<NotificationRoute> Route(Harness h, string type = "tickets.assigned") =>
        h.Router.ResolveAsync(h.Type(type), "u1", null, CancellationToken.None);

    [Fact]
    public async Task Without_a_choice_the_defaults_of_the_type_apply()
    {
        var route = await Route(new Harness());

        Assert.Equal([NotificationChannels.Inbox, NotificationChannels.Mail], route.Channels);
        Assert.Equal(NotificationFrequency.Now, route.MailFrequency);
    }

    [Fact]
    public async Task A_user_switches_a_channel_off_and_picks_a_daily_summary()
    {
        var h = new Harness();
        h.Preferences.Choose("tickets.assigned", NotificationFrequency.Daily, (NotificationChannels.Inbox, false));

        var route = await Route(h);

        Assert.Equal([NotificationChannels.Mail], route.Channels);
        Assert.Equal(NotificationFrequency.Daily, route.MailFrequency);
    }

    [Fact]
    public async Task The_tenant_default_applies_until_the_user_chooses()
    {
        var h = new Harness();
        h.Policy.Policy = new()
        {
            DefaultChannels = [NotificationChannels.Inbox],
            DefaultMailFrequency = NotificationFrequency.Weekly,
        };

        var route = await Route(h);

        Assert.Equal([NotificationChannels.Inbox], route.Channels);
        Assert.Equal(NotificationFrequency.Weekly, route.MailFrequency);
    }

    [Fact]
    public async Task A_channel_that_is_not_possible_is_never_used_even_when_the_user_chose_it()
    {
        var h = new Harness();
        h.Policy.Policy = new() { DisabledChannels = new HashSet<string> { NotificationChannels.Mail } };
        h.Preferences.Choose("tickets.assigned", null, (NotificationChannels.Mail, true));

        Assert.Equal([NotificationChannels.Inbox], (await Route(h)).Channels);
    }

    [Fact]
    public async Task A_required_type_ignores_the_choice_of_the_user_and_mails_at_once()
    {
        var h = new Harness();
        h.Preferences.Choose(
            "identity.password-changed", NotificationFrequency.Off,
            (NotificationChannels.Inbox, false), (NotificationChannels.Mail, false));

        var route = await Route(h, "identity.password-changed");

        Assert.Equal([NotificationChannels.Inbox, NotificationChannels.Mail], route.Channels);
        Assert.Equal(NotificationFrequency.Now, route.MailFrequency);
    }

    [Fact]
    public async Task The_app_can_mark_a_type_required_and_a_choice_outside_the_offer_is_ignored()
    {
        var h = new Harness();
        h.Preferences.Choose("tickets.assigned", NotificationFrequency.Schedule(9, DayOfWeek.Friday));

        Assert.Equal(NotificationFrequency.Now, (await Route(h)).MailFrequency);

        h.Policy.Policy = new() { IsRequired = true };
        h.Preferences.Choose("tickets.assigned", NotificationFrequency.Off, (NotificationChannels.Inbox, false));
        Assert.Equal([NotificationChannels.Inbox, NotificationChannels.Mail], (await Route(h)).Channels);
    }

    [Fact]
    public async Task No_mail_choice_takes_mail_out_of_the_route()
    {
        var h = new Harness();
        h.Preferences.Choose("tickets.assigned", NotificationFrequency.Off);

        Assert.Equal([NotificationChannels.Inbox], (await Route(h)).Channels);
    }

    [Fact]
    public async Task A_type_with_one_mail_choice_gives_the_user_no_pick()
    {
        var h = new Harness();
        h.Policy.Policy = new() { CanUserChoose = false };
        h.Preferences.Choose("tickets.assigned", NotificationFrequency.Daily);

        Assert.Equal(NotificationFrequency.Now, (await Route(h)).MailFrequency);
    }

    [Fact]
    public async Task A_required_notice_still_arrives_when_the_policy_has_no_default_channels()
    {
        var h = new Harness();
        h.Policy.Policy = new() { DefaultChannels = [] };

        var type = h.Type("identity.password-changed");
        var route = await h.Router.ResolveAsync(type, "u1", null, CancellationToken.None);

        Assert.NotEmpty(route.Channels);
    }

    [Fact]
    public async Task A_required_notice_falls_back_to_a_channel_that_is_allowed()
    {
        var h = new Harness();
        h.Policy.Policy = new() { DisabledChannels = new HashSet<string> { NotificationChannels.Inbox } };

        var type = h.Type("identity.password-changed");
        var route = await h.Router.ResolveAsync(type, "u1", null, CancellationToken.None);

        Assert.Equal([NotificationChannels.Mail], route.Channels);
    }

    [Fact]
    public async Task A_required_notice_with_every_channel_disabled_is_refused_and_not_dropped_silently()
    {
        var h = new Harness();
        h.Policy.Policy = new()
        {
            DisabledChannels = new HashSet<string> { NotificationChannels.Inbox, NotificationChannels.Mail },
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            h.Router.ResolveAsync(h.Type("identity.password-changed"), "u1", null, CancellationToken.None));

        Assert.Contains("no channel left", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_choice_of_a_user_is_read_for_the_open_tenant_only()
    {
        var h = new Harness();
        var tenant = Guid.NewGuid();
        h.Preferences.ChooseIn(tenant, "tickets.assigned", NotificationFrequency.Off);

        var type = h.Type("tickets.assigned");
        var other = await h.Router.ResolveAsync(type, "u1", Guid.NewGuid(), CancellationToken.None);
        var mine = await h.Router.ResolveAsync(type, "u1", tenant, CancellationToken.None);

        Assert.Contains(NotificationChannels.Mail, other.Channels);
        Assert.DoesNotContain(NotificationChannels.Mail, mine.Channels);
    }
}
