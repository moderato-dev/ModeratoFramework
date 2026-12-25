# Moderato.Modules.MailTemplates

Optional module (ADR-0070): admins change the text of the app's Markdown mails on a screen, per language, with versions, preview and a test mail to themselves. The text in code stays the original. Schema `mailTemplates`. Never needed to send mail.

## Install
1. `<PackageReference Include="Moderato.Modules.MailTemplates" />` in every host that sends mail (the job that sends reads the changed text), next to the [mail module](Moderato.Modules.Mail.md).
2. `mailTemplates` in `UsedBy` of the mail module: the test mail goes through the outbox of this module.
3. Migration: `.AddMailTemplates()` in the app's Migrator ([Moderato.Modules.MailTemplates.Migrations](Moderato.Modules.MailTemplates.Migrations.md)).
4. Permissions in the roles: `MailTemplatesPermissions`, see below.

## Use
```csharp
builder.AddMailModule(mail => mail
    .UsedBy("identity", "mailTemplates")
    .UseSqlServerConnectionString("Mail", fallbackName: "Default"));
builder.AddMailTemplatesModule(texts => texts
    .UseSqlServerConnectionString("MailTemplates", fallbackName: "Default")
    .UseLanguages("en", "nl")
    .EditableBy<ResetPasswordMail>(MailTextEditors.PlatformAdmin)
    .OthersEditableBy(MailTextEditors.PlatformAndTenantAdmin));
```
|API|Meaning|
|-|-|
|`EditableBy<T>(editors)`|Who changes this mail (`MailTextEditors`, namespace `Moderato.Modules.MailTemplates.Domain`): `None`, `PlatformAdmin`, `TenantAdmin`, `PlatformAndTenantAdmin`|
|`OthersEditableBy(editors)`|The same for every other mail. The app does not start while a Markdown mail has no choice: there is no default|
|`UseLanguages(codes)`|The languages an admin can write|
|`MailTemplatesPermissions`|`mail-templates.texts.manage-tenant` (own organisation) · `mail-templates.texts.manage-platform` (every organisation; platform users only)|

Text in use: the tenant's, else the platform's, else the original in code; each per language.

## API (`/api/moderato/mail-templates`; the platform's the same behind `/platform`)
|Endpoint|What|
|-|-|
|`GET /texts`|Every mail with name, description, whether it can be changed, and the changed languages|
|`GET` · `PUT` · `DELETE /texts/{mailType}/{language}`|Text in use, original and fields · save (`If-Match`) · back to the text below|
|`GET …/versions`|Every change, newest first|
|`POST …/preview` · `POST …/test-mail`|The sent text with sample data · the same as a mail to the own address of the admin, never another|

## Screens
`@moderato-dev/module-mail-templates` (en, nl, fr, de); `mailTemplatesMessages` in `featureMessages`. It needs the UI module [`ui-markdown`](../../../../moderato-react/skills/react-frontend/references/ui-and-styling.md#ui-modules).
|Export|Where|Permission|
|-|-|-|
|`mailTemplatesFeature`|`features`: `/mail-templates`|`…manage-tenant`|
|`platformMailTemplatesFeature`|`features`: `/platform-mail-templates`. An app without tenants uses only this one|`…manage-platform`|
|`mailTemplatesAdminPart`|[`adminArea([...])`](../../../../moderato-react/skills/react-frontend/references/admin-area.md)|`…manage-tenant`|

## Rules
- Admins write Markdown with the fields and [blocks](Moderato.Mail.Templates.md) of a mail in code. Saving checks the text: HTML, a link that is not http, https, mailto or tel, an unknown field, a filter or tag that is not allowed, more than 3 nested loops or a mail that becomes too long is refused at its field.
- A mail with a secret link (reset password): think before a tenant admin may change it; the text around the link is then theirs.
- A text that no longer fits the mail in code (a field was removed) is not sent: the original goes out, with a warning in the log and on the screen.
- Name and description on the screen: translation keys `mail.<mail type>.name` and `mail.<mail type>.description` in the locales of the module; without them the type name and `Description`.
- Preview and test use [`Sample`](Moderato.Mail.Abstractions.md) of the mail type, else made-up values. The preview shows no remote images (content security policy), so no tenant logo; the test mail does.
- Audited: `audit.mail-templates.text-changed`, `.text-reset`, `.test-sent`; without the text, which the versions keep.
- [Mail](../../dotnet-backend/references/mail.md) · [ADR-0070](../../../../../../docs/adr/0070-backend-mail.md)
