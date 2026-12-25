using System.Net;
using System.Text.RegularExpressions;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

/// <summary>The colours of the master layout and the building blocks; the app sets them once (ML-06).</summary>
public sealed class MailLayoutOptions
{
    /// <summary>The brand colour (<c>#rrggbb</c>): header line and buttons. A tenant's <c>color</c> branding value
    /// overrides it.</summary>
    public string BrandColor { get; set; } = "#2563eb";

    /// <summary>The text colour.</summary>
    public string TextColor { get; set; } = "#1f2937";

    /// <summary>The page background.</summary>
    public string BackgroundColor { get; set; } = "#f3f4f6";

    /// <summary>The background of the highlighted box.</summary>
    public string BoxColor { get; set; } = "#eff6ff";

    /// <summary>The footer text of every mail, plain text (escaped); empty = only the app and tenant name.</summary>
    public string FooterText { get; set; } = "";
}

/// <summary>The master layout, owned by code: header, footer and branding around the body of a Markdown mail. Register
/// your own before <c>AddModeratoMailTemplates</c> to replace the default.</summary>
public interface IMailLayout
{
    /// <summary>Puts the body into the layout.</summary>
    /// <param name="bodyHtml">The body, already HTML.</param>
    /// <param name="context">The context variables.</param>
    /// <param name="style">The colours of this mail (the tenant's brand colour applied).</param>
    /// <returns>The whole HTML document.</returns>
    string Html(string bodyHtml, MailContext context, MailStyle style);

    /// <summary>Puts the plain body into the plain text layout.</summary>
    /// <param name="bodyText">The plain text body.</param>
    /// <param name="context">The context variables.</param>
    /// <returns>The whole plain text.</returns>
    string Text(string bodyText, MailContext context);
}

/// <summary>The colours used by the layout and the building blocks of one mail.</summary>
/// <param name="Brand">The brand colour.</param>
/// <param name="Text">The text colour.</param>
/// <param name="Background">The page background.</param>
/// <param name="Box">The highlighted box background.</param>
public sealed record MailStyle(
    string Brand,
    string Text,
    string Background,
    string Box
);

internal sealed class DefaultMailLayout(
    Microsoft.Extensions.Options.IOptions<MailLayoutOptions> options
) : IMailLayout
{
    // Outlook on Windows ignores max-width, so only there a table of a fixed width goes around it. No media query: some
    // mail programs drop them.
    private const string OutlookStart = "<!--[if mso]><table role=\"presentation\" width=\"600\" cellpadding=\"0\" "
        + "cellspacing=\"0\"><tr><td><![endif]-->";

    private const string OutlookEnd = "<!--[if mso]></td></tr></table><![endif]-->";

    public string Html(string bodyHtml, MailContext context, MailStyle style)
    {
        var name = Encode(context.Tenant?.Name ?? context.App.Name);
        var header = context.Tenant?.Branding.TryGetValue("logo", out var logo) == true
            && Uri.TryCreate(logo, UriKind.Absolute, out var logoUrl) && logoUrl.Scheme == Uri.UriSchemeHttps
            ? $"<img src=\"{Encode(logoUrl.AbsoluteUri)}\" alt=\"{name}\" height=\"40\" "
                + "style=\"border:0;height:auto;max-height:40px;max-width:100%\">"
            : $"<strong style=\"font-size:18px\">{name}</strong>";
        var preferences = context is { Kind: MailKind.Notification, Links.NotificationPreferences: { } page }
            ? $"<p><a href=\"{Encode(page.AbsoluteUri)}\" "
                + $"style=\"color:{style.Brand}\">Notification preferences</a></p>"
            : "";
        var footerText = options.Value.FooterText;
        var footer = footerText.Length > 0 ? $"<p>{Encode(footerText)}</p>" : "";
        var language = Encode(context.Recipient.Language);
        return $"<!DOCTYPE html><html lang=\"{language}\"><head><meta charset=\"utf-8\">"
            + "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"></head>"
            + $"<body style=\"margin:0;background:{style.Background};"
            + $"font-family:Arial,Helvetica,sans-serif;color:{style.Text}\">"
            + "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\"><tr>"
            + "<td align=\"center\" style=\"padding:16px 8px\">"
            + OutlookStart
            + "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" "
            + "style=\"width:100%;max-width:600px;table-layout:fixed;"
            + "word-break:break-word;background:#ffffff;border-radius:6px\">"
            + $"<tr><td style=\"padding:20px;border-bottom:3px solid {style.Brand}\">{header}</td></tr>"
            + $"<tr><td style=\"padding:20px;font-size:16px;line-height:1.5\">{bodyHtml}</td></tr>"
            + "<tr><td style=\"padding:16px 20px;font-size:12px;color:#6b7280\">"
            + $"<p>{name}</p>{footer}{preferences}</td></tr></table>{OutlookEnd}</td></tr></table></body></html>";
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    public string Text(string bodyText, MailContext context)
    {
        var name = context.Tenant?.Name ?? context.App.Name;
        var footer = options.Value.FooterText;
        var preferences = context is { Kind: MailKind.Notification, Links.NotificationPreferences: { } page }
            ? $"\nNotification preferences: {page.AbsoluteUri}"
            : "";
        return $"{bodyText.TrimEnd()}\n\n--\n{name}{(footer.Length > 0 ? $"\n{footer}" : "")}{preferences}\n";
    }
}

// The colours of every layout, also an app's own: from the options and the tenant's branding.
internal static partial class MailStyles
{
    // A tenant's colour only when it is a plain hex colour: it ends up in a style attribute.
    public static MailStyle Of(MailLayoutOptions settings, MailContext context)
    {
        var brand = context.Tenant?.Branding.TryGetValue("color", out var color) == true && HexColor().IsMatch(color)
            ? color
            : settings.BrandColor;
        return new MailStyle(Safe(brand, "#2563eb"), Safe(settings.TextColor, "#1f2937"),
            Safe(settings.BackgroundColor, "#f3f4f6"), Safe(settings.BoxColor, "#eff6ff"));
    }

    private static string Safe(string color, string fallback) => HexColor().IsMatch(color) ? color : fallback;

    [GeneratedRegex("^#[0-9a-fA-F]{6}$", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex HexColor();
}
