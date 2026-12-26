# Moderato.Mail

Sends a queued mail (ADR-0070): decrypts it, writes it at send time (current text), picks the language and sender, keeps within the provider limit per tenant and hands it to the provider.

## Install
1. `<PackageReference Include="Moderato.Mail" />` (the mail module references it).
2. `services.AddModeratoMail(o => ...)`, or only the configuration section; options are validated on start.
3. Per mail type: `services.AddMailTemplate<ResetPassword>()`. One `IMailRecipientLanguage` per recipient kind.
4. One provider package: [Smtp](Moderato.Mail.Smtp.md) or [AzureCommunication](Moderato.Mail.AzureCommunication.md), or your own `IMailTransport`. The app does not start without one: there is no default.

## Configure
Section `Moderato:Mail`.
|Setting|Default|Meaning|
|-|-|-|
|`AppName`, `AppUrl`|required|Context variables `app`; base of the links|
|`System`|required|The one sender of the app: `Address`, `DisplayName`, `ReplyTo`|
|`Profiles`|none|Named senders (support, billing), each with own From and Reply-To|
|`DefaultLanguage`, `DefaultTimeZone`|`en`, `UTC`|When the builder, template and recipient say nothing|
|`SignInPath`, `AccountPath`|`/sign-in`, `/account`|The `Links` variables, on the address of the mail's tenant (`ITenantLinks`); `Links.Home` = the start of the app there, the base of your own links|
|`NotificationPreferencesPath`|none|The page with the notification preferences; not set = no mail links to it|
|`UnsubscribePath`, `UnsubscribeScope`|`/mail/unsubscribe`, `ThisType`|One-click unsubscribe address and what one click switches off: this type, or `AllOptional` (the app chooses)|
|`MaxMailsPerMinute`|0 (off)|Throttling per tenant and provider, counted per app instance (N instances send up to N times the limit: divide it); a full minute reschedules the mail without using an attempt|
|`MaxAttempts`|8|Attempts (backoff 30 s doubling) before a mail is listed as failed|
|`FailedRetention`|30 days|How long a failed mail stays in the list|
|`Protection:TestMailbox`|none|Acceptance: every recipient not listed gets nothing; this mailbox gets the mail, subject `[to: original@x.com] ...`|
|`Protection:AllowedAddresses`, `AllowedDomains`|none|Recipients that get the mail normally (needs `TestMailbox`)|
|`Protection:IsSendingToEveryone`|`false`|Outside production: the explicit choice to send to everyone; not together with `TestMailbox`|

## Use
|API|Meaning|
|-|-|
|`MailDelivery.DeliverAsync(payload)`|`Sent`, `Dropped` (too late, logged) or `Throttled` (`RetryAfter`); a failure throws `MailSendException` with the mail type and the kind of failure, never mail data|
|`IMailRenderer`|Writes the mail; default calls `template.Render`; the templates package replaces it|
|`IMailUnsubscribeHandler`, `MailUnsubscribeTokens`|Optional notifications get `List-Unsubscribe` (one click, RFC 8058); the handler switches the mail off; endpoint in [Moderato.Mail.AspNetCore](Moderato.Mail.AspNetCore.md). Required for any optional notification type|
|`IMailAttachmentSource`|Reads `MailAttachmentRef` files when sending; default: the keyed, scoped `IFiles` of `MailAttachmentRef.Module`, opened in a scope of the mail's tenant (`OpenAsync(file, tenantId, ct)`), `Clean` files only (a file not clean yet fails the attempt, so the job tries again)|
|`IMailTenantSource`|Optional: tenant name, slug and branding for the `Tenant` variable|
|`IMailVault`|Encrypts waiting mails; Data Protection in [Moderato.Mail.Messaging](Moderato.Mail.Messaging.md)|

Language: builder `InLanguage` > template `Language` > resolver of the recipient kind > `DefaultLanguage`.

## Rules
- Outside production a provider that really delivers does not start without `Protection:TestMailbox` or `Protection:IsSendingToEveryone`. A provider with `IsDevCatcher` (Mailpit) needs neither. Production is `IHostEnvironment.IsProduction()`.
- Logs and errors hold the mail type and the exception type only.
- [Mail](../../dotnet-backend/references/mail.md) · [ADR-0070](../../../../../../docs/adr/0070-backend-mail.md)
