# ADR-0071: Notifications: types in code, channels chosen by the client app, on top of mail

Accepted · backend · 2026-12-23

## Context
- Users must hear what happens in the app, where they work: in the app, by mail, on their phone (#355).
- Apps differ in channels, in how much users may choose, and in whether they have tenants.
- Mail (ADR-0070) is a transport: it does not know who wants to hear what.

## Decision
**Notification or mail**
- A notification is only for users of the app. Someone outside the app gets a transactional mail, which bypasses notifications.

**Types, in code per module**
- A type has a key, a name, a description, the recipient rule, default channels, required or not, a text per channel and per language, and its actions. Sending uses a fluent builder, like mail.
- Every notification has its own URL. A link, mail or push opens its detail screen, with a link to the item it is about.
- Actions such as "Approve" belong to the type. From a mail or push the normal way is: open the app and confirm there. The client app can allow a direct action per action, for harmless ones such as "Mark as read".

**Channels**
- One interface; a channel has connection settings, a translatable name and the code that sends. Each is its own opt-in package; the client app chooses and can write its own.
- First: app inbox, mail, web push (PWA).
- The client app sets which types may use which channels, and which are required. A user cannot switch a required one off.
- Mail channel: a mail template, optionally in the master layout, filled with subject, text and actions, plus a link to the preferences when the app has that page.
- Push: each type says whether its text may show details on a locked screen, or a neutral text. No default.
- Encrypting and sending push is our own package `Moderato.WebPush`, on the encryption classes in .NET, without other packages. It must reproduce the worked example of RFC 8291.

**Preferences**
- Per type and channel. The client app sets per type which mail choices exist (now, daily, weekly, no mail, or own schedules) and whether the user may pick. Tenant defaults come from the settings layers (ADR-0058).
- The unsubscribe button of mail programs (RFC 8058) works directly: a POST without page, sign-in or redirect. The client app chooses what it switches off: this type by mail, or all optional notification mails. Required mails do not get the button.

**App inbox**
- Bell, unread count, list, mark all read, archive. Read state is shared over devices and keeps when and where; summary mails skip read items. The client app sets how long items are kept.
- The bell polls; the client app sets how often. The way of updating sits behind an interface.
- Shows only the open tenant. Everything also works in apps without tenants.

**Editing texts and other platforms**
- Admins edit texts with the editor of the mail module, per channel. The client app chooses per type who may edit (as in ADR-0070).
- Built in #359: the opt-in module `Moderato.Modules.NotificationTemplates`, separate from the mail template module. Text per type, channel and language, tenant over platform over code. The dispatcher asks `INotificationTextSource`; the fields of a text are the plain values of the type record. Same rules as mail: Markdown with placeholders, no HTML, versions.
- Types and builder are in the core; delivery sits behind an abstraction, so an app can use a platform such as Novu without changing its code.

## Rejected
|Alternative|Why|
|-|-|
|Notifications to people outside the app|Inbox and preferences need a user; mail covers them|
|Unsubscribe button opens the preferences page|RFC 8058: the click must work without a page or sign-in|
|Actions in a mail always direct|Anyone with the mail could approve; mail scanners open links|
|Live bell in the first release|Extra services for apps that do not need it; polling works everywhere|
|`WebPush` or `Lib.Net.Http.WebPush` package|Both bring `Portable.BouncyCastle` from 2021; .NET has what is needed|
|One list over all tenants now|Mixes data of several customers, against a session per tenant (ADR-0064)|

## Consequences
- #356 builds types, builder and preferences, #357 the inbox, #456 the push package, #358 and #176 the channels, #359 the editing of texts. Needs the mail release (ADR-0070).
- We maintain the push encryption ourselves; it gets an independent security review.
- With polling a notification appears after a short delay.
- A direct action needs its own safe link: for one user, one action, limited in time, and the user's permission is checked at the click.
- Later: Teams and Slack (#452), live updates (#453), grouping and views over tenants (#360), quiet hours and fallback (#361).
