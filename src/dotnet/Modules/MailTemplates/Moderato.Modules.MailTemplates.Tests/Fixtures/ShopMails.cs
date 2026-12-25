using Moderato.Mail.Abstractions;

namespace Moderato.Modules.MailTemplates.Tests.Fixtures;

public sealed record OrderPlaced(string Number, string Link) : IMailTemplate<OrderPlaced>, IMarkdownMail
{
    public static string Name => "shop.order-placed";

    public static string Description => "Sent when a customer placed an order.";

    public MarkdownMailText Text(string language) => language == "nl"
        ? new("Bestelling {{ number }}", "Dank je, [bekijk]({{ link }})")
        : new("Order {{ number }}", "Thank you, [open]({{ link }})");
}

public sealed record Invoice(string Number) : IMailTemplate<Invoice>, IMarkdownMail
{
    public static string Name => "shop.invoice";

    public static string Description => "Sent with every invoice.";

    public MarkdownMailText Text(string language) => new("Invoice {{ number }}", "See the invoice.");
}

public sealed record SecurityNotice(string Reason) : IMailTemplate<SecurityNotice>, IMarkdownMail
{
    public static string Name => "shop.security-notice";

    public static string Description => "Sent after a change of the security settings.";

    public MarkdownMailText Text(string language) => new("Security", "{{ reason }}");
}
