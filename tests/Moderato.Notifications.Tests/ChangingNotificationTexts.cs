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

        Assert.Equal("[ticket]", NotificationTextRules.ValuesOf(sample, "en")["ticket"]);
    }

    [Fact]
    public void A_sample_of_every_plain_type_can_be_made()
    {
        var sample = (EveryPlainType)NotificationTextRules.Sample(NotificationTypeDefinition.Of<EveryPlainType>());

        Assert.Equal(EveryPlainType.Colour.Green, sample.Shade);
        Assert.True(sample.IsOn);
        Assert.NotEqual(default, sample.Letter);
        Assert.NotNull(sample.Maybe);
        Assert.Equal(15, sample.When.Day);
    }

    [Fact]
    public void Dates_and_numbers_are_written_in_the_culture_of_the_language()
    {
        var model = new EveryPlainType
        {
            When = new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero),
            Amount = 1.5m,
        };

        var nl = NotificationTextRules.ValuesOf(model, "nl");
        var en = NotificationTextRules.ValuesOf(model, "en-US");

        Assert.Equal("1,5", nl["amount"]);
        Assert.StartsWith("15-01-2026", nl["when"], StringComparison.Ordinal);
        Assert.Equal("1.5", en["amount"]);
        Assert.StartsWith("1/15/2026", en["when"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_field_value_cannot_add_markdown_to_the_body_of_an_admin()
    {
        var h = new Harness();
        h.TextSource.Texts[("tickets.assigned", NotificationChannels.Mail, "nl")] = new("Ticket", "Open {{ ticket }}.");

        await h.Dispatcher.DispatchAsync(
            Harness.Queued(new TicketAssigned("**x** [a](javascript:1)", "7")), CancellationToken.None);

        var body = Assert.Single(h.Mail.Sent).Body;
        Assert.Equal("Open **x** [a](javascript:1).", NotificationMarkdownText.Plain(body));
    }
}

internal static class NotificationMarkdownText
{
    // What a reader sees of the body: the Markdown is shown as text, so nothing is formatted.
    public static string Plain(string body) =>
        System.Text.RegularExpressions.Regex.Replace(body, @"\\(.)", "$1");
}

internal sealed record EveryPlainType : INotificationType<EveryPlainType>
{
    public enum Colour { Green = 3, Red = 4 }

    public Colour Shade { get; init; }

    public char Letter { get; init; }

    public bool IsOn { get; init; }

    public int? Maybe { get; init; }

    public Guid Id { get; init; }

    public DateTimeOffset When { get; init; }

    public DateOnly Day { get; init; }

    public decimal Amount { get; init; }

    public static string Key => "tests.every-plain";

    public static string Description => "Every plain type.";

    public static string RecipientRule => "the user";

    public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox];

    public static IReadOnlyList<string> DefaultChannels => [NotificationChannels.Inbox];

    public static IReadOnlyList<NotificationFrequency> MailChoices => [];

    public static IReadOnlyList<NotificationAction> Actions => [];

    public NotificationText Title => NotificationText.Of("tests.every-plain.title");

    public NotificationText Body => NotificationText.Of("tests.every-plain.body");
}
