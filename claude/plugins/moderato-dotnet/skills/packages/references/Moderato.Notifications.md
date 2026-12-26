# Moderato.Notifications

Sending notifications (ADR-0071): the registry of types, the route per user, dispatching to channels in the language of the recipient, summary mails, one-click unsubscribe and direct action links.

## Install
1. `<PackageReference Include="Moderato.Notifications" />`
2. `services.AddModeratoNotifications()` and `services.AddNotificationType<T>()` per type (a wrong declaration fails at start, checked by a hosted service).
3. The app adds: `INotificationChannel`s, `INotificationUsers`, `INotificationPreferenceStore`, `INotificationTranslator`, for summaries `INotificationDigestStore` (the mail channel brings the `INotificationDigestSender`), for direct links `INotificationLinkSigner`. An app with only the inbox needs neither; with the mail channel the start fails without a digest store when a type has a summary choice, and without a signer when a mail type has a `CanRunDirectly` action.

## Use
|Type|What|
|-|-|
|`NotificationRouter`|Route = channels on + mail frequency: type default < tenant/app `INotificationPolicy` < user choice. Required = always the defaults (else the type's, else any allowed channel; none left = refused), mail at once. Not possible (`DisabledChannels`) = never|
|`NotificationDispatcher`|Queued notification to the channels of the route; translated per recipient; a summary choice holds the mail in the digest store|
|`INotificationTextSource`|Optional: a text that wins over the translation in code, asked per notification, type, channel and language (the [template module](Moderato.Modules.NotificationTemplates.md) provides it). `NotificationTextRules`: the placeholders of a type (`FieldsOf`), `Check` of a changed text, `Render`, `Sample`|
|`NotificationDigestRunner`|`RunAsync(now)` every hour: sends one summary per tenant and user that is due; skips read items; the digest store and sender store at once, so the job saves nothing; a failing send is logged and retried next run|
|`NotificationLinks`|`UnsubscribeTokenAsync` (none for a required type), `UnsubscribeAsync` (one-click POST, no page, no sign-in; the token holds the tenant, `INotificationPreferenceStore` is per tenant), `ActionToken` (only for `CanRunDirectly` actions), `ReadAction`|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`DirectActionLifetime`|7 days|How long a direct action link works|

## Rules
- The caller of a direct action link still checks the permission of the user at the click.
- [Notifications](../../dotnet-backend/references/notifications.md) · [ADR-0071](../../../../../../docs/adr/0071-backend-notifications.md)
