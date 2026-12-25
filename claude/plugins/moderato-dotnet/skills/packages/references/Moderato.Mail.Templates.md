# Moderato.Mail.Templates

Writes mails from Markdown with sandboxed Fluid placeholders, inside a master layout the app owns in code (ADR-0070). Fluid and Markdig.

## Install
1. `<PackageReference Include="Moderato.Mail.Templates" />` in the host.
2. `services.AddModeratoMailTemplates(o => o.BrandColor = "#0f766e")` (replaces the default `IMailRenderer`).
3. Mail types implement `IMarkdownMail` next to `IMailTemplate<TSelf>`.

## Use
```csharp
public sealed record OrderPlaced(string Number, string Link, IReadOnlyList<OrderLine> Lines)
    : IMailTemplate<OrderPlaced>, IMarkdownMail
{
    public static string Name => "sales.order-placed";
    public static string Description => "A customer placed an order.";

    public MarkdownMailText Text(string language) => new(
        "Order {{ number }} at {{ app.name }}",
        """
        Hello {{ recipient.displayName }}, thank you for order **{{ number }}**.

        ::: details
        | Item | Qty |
        |-|-|
        {% for line in lines %}| {{ line.name }} | {{ line.quantity }} |
        {% endfor %}
        :::

        ::: button
        [View order]({{ link }})
        :::
        """);
}
```
|Part|Rule|
|-|-|
|Placeholders|Fluid `{{ name }}`, `{% for %}`, `{% if %}`, filters. Model properties by their camelCase name; always available: `app`, `tenant`, `recipient`, `links`, `sender`, `date`, `branding`|
|Sandbox|Only public properties of the model graph and the context records; no code. Anything else is empty; a text stops after 50,000 steps or 500,000 characters (`MailTextException`; a changed text gives way to the original, with a warning). The tags `include`, `render`, `cycle` and `liquid` do not parse|
|Escaping|Every output is escaped as it is written out, whatever its type (lists too) or filter (`raw` has no effect): never Markdown or HTML (no injected links, tags or formatting); comparisons in `{% if %}` see the real value. Author text stays as written|
|Markdown|No raw HTML. Links and `<autolinks>`: http, https, mailto, tel only: another one is sent empty, in a text of an admin it is a problem (`MailTextProblemKind.Link`). The plain text version comes from the same Markdown (links as `text (url)`)|
|Blocks|`::: button` (one link), `::: box` (highlighted), `::: details` (a table); colours from the options and tenant brand for every layout (also your own). Mailpit HTML check (2026-12-25): 94% supported, 5% partial, 1% unsupported (`border-radius`, `<body>` styles); real mail program check not run yet (#351). Admins use the same|
|Layout|`IMailLayout` (header, footer, branding; tenant `logo` https URL and `color` `#rrggbb`); a notification footer links to the notification preferences when the app has that page (`NotificationPreferencesPath`). As wide as the screen, 600 px at most, without media queries; readable from 320 px. Register your own to replace the default|
|Contract|`MailTemplateCatalog.All()`: name, description, kind and model fields of every type, plus `ContextVariables`; `Original(name, language)`: the text in code. For editors (autocomplete, validation, preview)|
|Texts of admins|`MailTextEditing` (check, preview) and the port `IMailTextSource` (the changed text per type, language and tenant); ready: [Moderato.Modules.MailTemplates](Moderato.Modules.MailTemplates.md)|
|HTML in code|A type without `IMarkdownMail` keeps its own `Render`: whole HTML, no layout. `MailContent` rejects an empty plain text, so a missing one fails the first test of the mail|

## Configure
|`MailLayoutOptions`|Default|Meaning|
|-|-|-|
|`BrandColor`|`#2563eb`|Header line, buttons|
|`TextColor`, `BackgroundColor`, `BoxColor`|grey/blue defaults|Text, page, highlighted box|
|`FooterText`|empty|Extra footer line|

## Rules
- Test every mail type: render it with sample data and assert the subject and text.
- [Mail](../../dotnet-backend/references/mail.md) · [ADR-0070](../../../../../../docs/adr/0070-backend-mail.md)
