# Mail (ADR-0070)

One type per mail, in code; queued through the outbox of the calling module, in the transaction of the business change; sent by a job. Opt-in packages: [Mail.Abstractions](../../packages/references/Moderato.Mail.Abstractions.md) (Application), [Mail.Messaging](../../packages/references/Moderato.Mail.Messaging.md) (Infrastructure), [Modules.Mail](../../packages/references/Moderato.Modules.Mail.md) + one provider (host): [Mail.Smtp](../../packages/references/Moderato.Mail.Smtp.md) or [Mail.AzureCommunication](../../packages/references/Moderato.Mail.AzureCommunication.md), chosen explicitly.

## Flow
|Step|Who|What|
|-|-|-|
|1. Queue|Your handler|`mail.To(recipient).UseTemplate(new ResetPassword(link)).Queue()`: encrypted, in the outbox, audited when transactional|
|2. Commit|Your `SaveChanges`|Business change and mail row, or neither|
|3. Receive|Mail module|Schedules the job `mail.send`|
|4. Send|Job|Decrypts, writes the mail with the current text, language and sender, throttles, hands it to the provider|
|5. Fail|Job|Backoff retries; after `MaxAttempts` the mail is listed for the admins (type, time, error; never content)|

## Rules
- The model holds all data: nothing is fetched while sending. Never put a secret outside the model.
- Transactional mail (default) is audited without content; a notification (`Kind => MailKind.Notification`) is not.
- A time-bound mail sets `LatestSendTime` (reset: 1 hour); too late = dropped and logged.
- Sender: `MailSender.System` default; `Named("support")` for a profile; `OnBehalfOf(user)`: the user is Reply-To, never From.
- Language: builder `InLanguage` > template `Language` > `IMailRecipientLanguage` of the recipient kind > default.
- Logs and errors of a mail hold no mail data: log the type, never the address or the model.
- Register every mail type with `services.AddMailTemplate<T>()`; an unregistered type fails when queueing.
- Development and tests: Mailpit catches every mail (`eval "$(bash scripts/dev/start-mailpit.sh)"`, compose service `mailpit`); E2E tests read it through its API (`/api/v1/messages`). Never send real mail from development.
- Acceptance: the real provider with `Moderato:Mail:Protection` (listed addresses and domains get the mail, all others the test mailbox with the original recipient in the subject). Outside production a real provider does not start without that or `IsSendingToEveryone = true`.
