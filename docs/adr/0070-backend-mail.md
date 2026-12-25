# ADR-0070: Mail: typed mails, encrypted while waiting, filled in when sending

Accepted · backend · 2026-12-23

## Context
- Forgot password, email change (#233) and most modules must send mail; the framework has nothing for it (#227, #348).
- A mail often holds a secret link or personal data. A sent outbox row is deleted, a failed one stays (ADR-0019), so its content would stay readable in the database.
- Apps differ in provider, sender, wording and in who may change a text.

## Decision
**One type per mail, in code**
- A mail type has a name, a description (when it is sent, or its goal), its own model, and a text per language. The owning module declares it and queues it with a fluent builder:
```csharp
mail.To(user).UseTemplate<ResetPassword>(model).From(profile).Queue();
```
- Mail to people outside the app is a transactional mail, never a notification. A mailbox and newsletters are not part of this.

**Waiting and sending**
- Queued through the outbox in the business transaction (ADR-0019), sent by a job with retries and throttling per tenant and provider.
- The module puts all data in the mail when queueing. Every waiting mail is stored encrypted with ASP.NET Core Data Protection, recipient included, failed ones too.
- The text is filled in when sending, with the current template and layout.
- A mail type can have a latest send time (password reset: 1 hour). Too late = dropped and logged.
- Failed after all retries: an admin list with type, time and error, never the content; actions "Send again" and "Delete". Failed mails are removed after a period the client app sets.
- Transactional mails are audited: who, type, recipient; no content.

**Text**
- Markdown (Markdig) with Fluid placeholders: values escaped, only allow-listed members, no code. Always available: app, tenant, recipient, links, send date, sender.
- Ready building blocks: button, highlighted box, table of details. Colours come from the master layout, which the app owns in code.
- The plain text version comes from the same Markdown.
- A developer may write a whole mail in HTML in code; the plain text version is then written too, a missing one fails the build or a test.
- A resolver picks the language per recipient; the mail may override it.
- Attachments come from the files package, `Clean` files only (ADR-0059).

**Admins edit texts (optional module)**
- The client app chooses per mail type who may edit: nobody, platform admin, tenant admin, or both. A tenant's text wins over the platform's, which wins over the original.
- Admins write Markdown, never HTML. They see the original, the name and the description; texts per language, versions, preview and a test send to themselves.

**Providers**
- One port, each provider its own opt-in package: SMTP (`MailKit`) and Azure Communication Services (`Azure.Communication.Email`). An app can write its own. No default: the app does not start without a choice.
- The Azure package itself is released rarely; its security fixes come through `Azure.Core`. Our package references a current `Azure.Core` directly, so Dependabot keeps it up to date.
- Sender: one per app, plus profiles: system, named, on behalf of a user (that user only as Reply-To, never as From).
- Development and test send to Mailpit, a container that catches every mail. E2E tests read mails through its API and use its HTML check.
- Acceptance sends through the real provider (Azure, SMTP, later AWS), so it is proven before production. Listed addresses and domains get the mail normally; all others go to one test mailbox, with the original recipient in the subject.
- Outside production, an app with a real provider does not start until it sets this protection or explicitly chooses to send to everyone.

## Rejected
|Alternative|Why|
|-|-|
|Queue only ids, the module fetches the data while sending|A second method per mail in every module; the module already has the data when it queues|
|Store waiting mails readable|Secret links and personal data stay in the database when a mail fails|
|HTML for admins|Unsafe content and broken layouts|
|Plain text made from HTML|Poor result for complex layouts, extra converter|
|Only a warning when the protection is missing|Easily missed; real customers get test mails|
|Mailpit in acceptance too|The real provider would first be tested in production|
|`MarkdownEditor` (Milkdown) for the texts of admins|It rewrites placeholders, loops and blocks, so the mail breaks (measured, #352); a text field that offers the fields keeps every character|
|Scriban|Escaping values is not the default|
|smtp4dev|Mailpit has an API for E2E tests and an HTML check|

## Consequences
- #349 builds the core, #350 the providers and Mailpit, #351 the templates, #352 the admin module, #233 uses it.
- The Data Protection keys must be stored safely and shared by all instances: without them waiting mails cannot be read.
- A mail shows the data from the moment of queueing, in the wording from the moment of sending.
- Later: SendGrid and Amazon SES (#448), delivery status (#353), a provider or domain per tenant (#354).
