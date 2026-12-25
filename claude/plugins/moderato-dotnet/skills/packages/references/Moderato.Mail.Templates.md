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
|Sandbox|Only public properties of the model graph and the context records; no includes, no code. Anything else is empty|
|Escaping|Every string value is escaped: a value is never Markdown or HTML (no injected links, tags or formatting). Author text stays as written|
|Markdown|No raw HTML. Links: http, https, mailto, tel only. The plain text version comes from the same Markdown (links as `text (url)`)|
|Blocks|`::: button` (one link), `::: box` (highlighted), `::: details` (a table); colours from the layout, checked in several mail programs. Admins use the same|
|Layout|`IMailLayout` (header, footer, branding; tenant `logo` https URL and `color` `#rrggbb`); a notification footer links to the notification preferences. Register your own to replace the default|
|Contract|`MailTemplateCatalog.All()`: name, description, kind and model fields of every type, plus `ContextVariables`: for editors (autocomplete, validation, preview)|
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
