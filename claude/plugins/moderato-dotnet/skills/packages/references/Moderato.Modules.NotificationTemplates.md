# Moderato.Modules.NotificationTemplates

Optional module (ADR-0071): admins change the text of the app's notifications on a screen, per notification type, channel (app, mail, push) and language, with versions and a preview. The text in code stays the original. Schema `notificationTemplates`. Separate from the [mail template module](Moderato.Modules.MailTemplates.md); each is opt-in. Never needed to send a notification.

## Install
1. `<PackageReference Include="Moderato.Modules.NotificationTemplates" />` in every host that sends notifications (the job that dispatches reads the changed text), next to [`Moderato.Notifications`](Moderato.Notifications.md).
2. Migration: `.AddNotificationTemplates()` in the app's Migrator ([Moderato.Modules.NotificationTemplates.Migrations](Moderato.Modules.NotificationTemplates.Migrations.md)).
3. Permissions in the roles: `NotificationTemplatesPermissions`, see below.

## Use
```csharp
builder.AddNotificationTemplatesModule(texts => texts
    .UseSqlServerConnectionString("NotificationTemplates", fallbackName: "Default")
    .UseLanguages("en", "nl")
    .EditableBy<TicketAssigned>(TemplateTextEditors.PlatformAndTenantAdmin)
    .OthersEditableBy(TemplateTextEditors.None));
```
|API|Meaning|
|-|-|
|`EditableBy<T>(editors)`|Who changes the texts of this type (`TemplateTextEditors`, namespace `Moderato.Modules.NotificationTemplates.Domain`): `None`, `PlatformAdmin`, `TenantAdmin`, `PlatformAndTenantAdmin`|
|`OthersEditableBy(editors)`|The same for every other type. The app does not start while a type has no choice: there is no default|
|`UseLanguages(codes)`|The languages an admin can write|
|`NotificationTemplatesPermissions`|`notification-templates.texts.manage-tenant` (own organisation) · `notification-templates.texts.manage-platform` (every organisation; platform users only)|

Text in use: the tenant's, else the platform's, else the original in code; each per type, channel and language. The module registers `INotificationTextSource`; the dispatcher asks it for every channel and falls back to the translation in code.

## API (`/api/moderato/notification-templates`; the platform's the same behind `/platform`)
|Endpoint|What|
|-|-|
|`GET /texts`|Every type with name, description, whether it can be changed, and per channel the changed languages|
|`GET` · `PUT` · `DELETE /texts/{typeKey}/{channel}/{language}`|Text in use, original and fields · save (`If-Match`) · back to the text below|
|`GET …/versions`|Every change, newest first|
|`POST …/preview`|The text with sample values; saves nothing|

## Screens
`@moderato-dev/module-notification-templates` (en, nl, fr, de); `notificationTemplatesMessages` in `featureMessages`. It needs the UI module [`ui-markdown`](../../../../moderato-react/skills/react-frontend/references/ui-and-styling.md#ui-modules), as the mail texts.
|Export|Where|Permission|
|-|-|-|
|`notificationTemplatesFeature`|`features`: `/notification-templates`|`…manage-tenant`|
|`platformNotificationTemplatesFeature`|`features`: `/platform-notification-templates`. An app without tenants uses only this one|`…manage-platform`|
|`notificationTemplatesAdminPart`|[`adminArea([...])`](../../../../moderato-react/skills/react-frontend/references/admin-area.md)|`…manage-tenant`|

## Rules
- Same rules as mail: Markdown with `{{ field }}` placeholders, no HTML, every change a version. The fields of a type are its plain values (text, number, date, yes/no); the title is one line.
- Saving checks the text: HTML, an unknown field, a placeholder that is not closed, an empty text or a title with more than one line is refused at its field.
- A text that no longer fits the type in code (a field was removed) is not sent: the original goes out, with a warning on the screen.
- Name on the screen: translation key `notification.<type key>.name` in the locales of the app; without it the type key. The original text on the screen is the translation in code of a sample of the type (`[field]` for text), so every editable type must have values that make a sample; the app does not start when it cannot.
- A required type (a security notice): think before a tenant admin may change it.
- Audited: `audit.notification-templates.text-changed`, `.text-reset`; without the text, which the versions keep.
- [Notifications](../../dotnet-backend/references/notifications.md) · [ADR-0071](../../../../../../docs/adr/0071-backend-notifications.md)
