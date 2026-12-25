# Moderato.Mail.Smtp

Sends mail over SMTP with MailKit: any SMTP relay, and Mailpit in development (ADR-0070).

## Install
1. `<PackageReference Include="Moderato.Mail.Smtp" />` in the host.
2. `services.AddModeratoMailSmtp(builder.Configuration)`: the explicit provider choice; there is no default.

## Use
```csharp
services.AddModeratoMail(builder.Configuration);
services.AddModeratoMailSmtp(builder.Configuration);
```
Development, Mailpit (`eval "$(bash scripts/dev/start-mailpit.sh)"` or `docker compose up -d mailpit`):
```json
{ "Moderato": { "Mail": { "Smtp": { "Host": "localhost", "Port": 1025, "Security": "None", "IsDevCatcher": true } } } }
```

## Configure
|Setting (`Moderato:Mail:Smtp:…`)|Default|Meaning|
|-|-|-|
|`Host`|required|SMTP server|
|`Port`|0|0 = the default of `Security`|
|`Security`|`StartTlsWhenAvailable`|`MailKit.Security.SecureSocketOptions`: `None`, `SslOnConnect`, `StartTls`, ...|
|`UserName`, `Password`|none|Both or neither; the password in a secret store|
|`IsDevCatcher`|`false`|The server only catches mail (Mailpit): no recipient protection needed outside production|

A wrong or missing setting stops the start.

## Rules
- Sets `List-Unsubscribe` and `List-Unsubscribe-Post` when the mail has an unsubscribe address, and adds the attachments.
- Outside production a real SMTP server needs `Moderato:Mail:Protection` (see [Moderato.Mail](Moderato.Mail.md)); a catcher does not.
- Tests: Mailpit as a container, its API (`/api/v1/messages`) reads what was sent; `-p:ModeratoMailTests=true` (Docker host).
- [Mail](../../dotnet-backend/references/mail.md) · [ADR-0070](../../../../../../docs/adr/0070-backend-mail.md)
