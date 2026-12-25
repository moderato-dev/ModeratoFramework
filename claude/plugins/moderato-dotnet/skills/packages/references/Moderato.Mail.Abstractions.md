# Moderato.Mail.Abstractions

What a module's Application sees of mail (ADR-0070): a mail type in code, the fluent builder, senders and the provider port. No provider SDK.

## Install
1. `<PackageReference Include="Moderato.Mail.Abstractions" />`
2. Queue through the keyed `IMail` of your module ([Moderato.Mail.Messaging](Moderato.Mail.Messaging.md)); register the mail type with `services.AddMailTemplate<T>()` ([Moderato.Mail](Moderato.Mail.md)).

## Use
```csharp
public sealed record ResetPassword(string Link) : IMailTemplate<ResetPassword>
{
    public static string Name => "identity.reset-password";   // <module>.<kebab-name>, never renamed
    public static string Description => "A user asked to reset the password.";
    public static TimeSpan? LatestSendTime => TimeSpan.FromHours(1);   // later = dropped and logged

    public MailContent Render(MailContext context) =>
        new($"Reset your {context.App.Name} password", $"Hello {context.Recipient.DisplayName}, use {Link}");
}

mail.To(MailRecipient.User(user.Id, user.Email, user.Name)).UseTemplate(new ResetPassword(link)).Queue();   // before SaveChanges
```
|API|Meaning|
|-|-|
|`IMailTemplate<TSelf>`|A mail type: record = the data of one mail; `Name`, `Description`, `LatestSendTime`, `Kind`, `IsRequired` (a notification the user cannot switch off), `Render(context)`; `Sample`: the example an admin sees in a preview (default: made-up values)|
|`IMarkdownMail`|A mail type written in Markdown with Fluid placeholders, `Text(language)`; rendered by [Moderato.Mail.Templates](Moderato.Mail.Templates.md)|
|`MailBuilder`|`UseTemplate(model)`, `From(sender)`, `InLanguage(code)`, `Attach(MailAttachmentRef(module, ownerType, ownerId, fileId))` (a `Clean` file of the files package; `module` = key of its `IFiles`), `Queue()`|
|`MailSender`|`System` (default), `Named("support")`, `OnBehalfOf(user)`: the user is only Reply-To, never From|
|`MailKind`|`Transactional` (audited) or `Notification` (not)|
|`MailContext`|Always available: `App`, `Tenant`, `Recipient` (name, language, time zone), `Links`, `SendDate`, `Sender`|
|`IMailTransport`|The port a provider package implements; `OutgoingMail` carries the HTML, `ListUnsubscribe` and `Attachments`|
|`IMailRecipientLanguage`|Language per recipient kind (user table, own data/CMS); register one per kind|

## Rules
- The model holds all data of the mail: nothing is fetched while sending. It is stored encrypted until sent.
- The plain text is always written (`MailContent.Text`, an empty one throws); HTML is optional. A whole mail in HTML is allowed in code, never for admins.
- [Mail](../../dotnet-backend/references/mail.md) · [ADR-0070](../../../../../../docs/adr/0070-backend-mail.md)
