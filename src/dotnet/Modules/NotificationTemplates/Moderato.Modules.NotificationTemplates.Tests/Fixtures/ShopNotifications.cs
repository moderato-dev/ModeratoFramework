using Moderato.Notifications;
using Moderato.Notifications.Abstractions;

namespace Moderato.Modules.NotificationTemplates.Tests.Fixtures;

public sealed record TicketAssigned(string Ticket, string Assignee) : INotificationType<TicketAssigned>
{
    public static string Key => "shop.ticket-assigned";

    public static string Description => "A ticket is assigned to you.";

    public static string RecipientRule => "the assignee";

    public static IReadOnlyList<string> Channels => [NotificationChannels.Inbox, NotificationChannels.Mail];

    public NotificationText Title => NotificationText.Of("shop.assigned.title", ("ticket", Ticket));

    public NotificationText Body => NotificationText.Of("shop.assigned.body", ("assignee", Assignee));
}

public sealed record Invoice(string Number) : INotificationType<Invoice>
{
    public static string Key => "shop.invoice";

    public static string Description => "An invoice is ready.";

    public static string RecipientRule => "the customer";

    public NotificationText Title => NotificationText.Of("shop.invoice.title", ("number", Number));

    public NotificationText Body => NotificationText.Of("shop.invoice.body");
}

public sealed record SecurityNotice(string Device) : INotificationType<SecurityNotice>
{
    public static string Key => "shop.security-notice";

    public static string Description => "A new device signed in.";

    public static string RecipientRule => "the user";

    public static bool IsRequired => true;

    public NotificationText Title => NotificationText.Of("shop.security.title");

    public NotificationText Body => NotificationText.Of("shop.security.body", ("device", Device));
}

// The texts in code: key and language to text, with {name} for a parameter.
public sealed class ShopTranslator : INotificationTranslator
{
    private static readonly Dictionary<(string Key, string Language), string> Texts = new()
    {
        [("shop.assigned.title", "nl")] = "Ticket {ticket} toegewezen",
        [("shop.assigned.title", "en")] = "Ticket {ticket} assigned",
        [("shop.assigned.body", "nl")] = "{assignee} is aan de slag.",
        [("shop.assigned.body", "en")] = "{assignee} is on it.",
    };

    public string Translate(NotificationText text, string language) =>
        Texts.TryGetValue((text.Key, language), out var template)
            ? text.Parameters.Aggregate(
                template,
                (t, p) => t.Replace($"{{{p.Key}}}", p.Value, StringComparison.Ordinal))
            : $"{language}:{text.Key}";
}
