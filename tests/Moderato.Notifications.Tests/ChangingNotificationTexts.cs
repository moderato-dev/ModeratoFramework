using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Tests;

public sealed class ChangingNotificationTexts
{
    [Fact]
    public async Task A_text_of_an_admin_wins_in_its_channel_and_language_only()
    {
        var h = new Harness();
        h.TextSource.Texts[("tickets.assigned", NotificationChannels.Mail, "nl")] =
            new("Ticket {{ ticket }}", "Open {{ ticket }} (#{{ id }}).");

        await h.Dispatcher.DispatchAsync(Harness.Queued(new TicketAssigned("T-1", "7")), CancellationToken.None);

        var mail = Assert.Single(h.Mail.Sent);
        Assert.Equal("Ticket T-1", mail.Title);
        Assert.Equal("Open T-1 (#7).", mail.Body);
        Assert.Equal("nl:tickets.assigned.title:T-1", Assert.Single(h.Inbox.Sent).Title);
    }

    [Fact]
    public async Task A_text_with_a_field_the_type_no_longer_has_is_skipped()
    {
        var h = new Harness();
        h.TextSource.Texts[("tickets.assigned", NotificationChannels.Inbox, "nl")] = new("{{ gone }}", "Body");

        await h.Dispatcher.DispatchAsync(Harness.Queued(new TicketAssigned("T-1", "7")), CancellationToken.None);

        Assert.Equal("nl:tickets.assigned.title:T-1", Assert.Single(h.Inbox.Sent).Title);
    }

    [Fact]
    public void The_fields_of_a_type_are_its_plain_values_in_camel_case()
    {
        var fields = NotificationTextRules.FieldsOf(new Harness().Type("tickets.assigned"));

        Assert.Equal(["id", "ticket"], fields.Select(f => f.Name));
    }

    [Theory]
    [InlineData("<b>Hi</b>", "html")]
    [InlineData("Hi {{ nobody }}", "unknown-field")]
    [InlineData("Hi {{ ticket", "syntax")]
    [InlineData(" ", "empty")]
    public void A_text_with_html_an_unknown_field_or_open_braces_is_refused(string text, string code)
    {
        var fields = NotificationTextRules.FieldsOf(new Harness().Type("tickets.assigned"));

        var problems = NotificationTextRules.Check(text, isTitle: false, fields);

        Assert.Contains(problems, p => p.Code == code);
    }

    [Fact]
    public void A_title_is_one_line()
    {
        var problems = NotificationTextRules.Check("One\nTwo", isTitle: true, []);

        Assert.Contains(problems, p => p.Code == "multiline");
    }

    [Fact]
    public void A_sample_fills_text_values_with_their_field_name()
    {
        var sample = NotificationTextRules.Sample(new Harness().Type("tickets.assigned"));

        Assert.Equal("[ticket]", NotificationTextRules.ValuesOf(sample)["ticket"]);
    }
}
