# Moderato.Mail.AzureCommunication

Sends mail through Azure Communication Services Email (`Azure.Communication.Email`), with managed identity (ADR-0070).

## Install
1. `<PackageReference Include="Moderato.Mail.AzureCommunication" />` in the host.
2. `services.AddModeratoMailAzureCommunication(builder.Configuration)`: the explicit provider choice; there is no default.
3. With `Endpoint`: register a `TokenCredential` (`ManagedIdentityCredential`) in the host, or set `options.Credential`.

## Use
```csharp
services.AddModeratoMail(builder.Configuration);
services.AddSingleton<TokenCredential>(new DefaultAzureCredential());
services.AddModeratoMailAzureCommunication(builder.Configuration);
```

## Configure
|Setting (`Moderato:Mail:AzureCommunication:…`)|Meaning|
|-|-|
|`Endpoint`|`https://<resource>.communication.azure.com`; uses a `TokenCredential` (preferred)|
|`ConnectionString`|Alternative to `Endpoint`, from a secret store|

Exactly one of the two; a wrong or missing setting stops the start.

## Rules
- Sets `List-Unsubscribe` and `List-Unsubscribe-Post` when the mail has an unsubscribe address, and adds the attachments (mind the service's size limits).
- The sender address of `Moderato:Mail:System` must be a verified sender (MailFrom) of a domain linked to the resource.
- Role: `Communication and Email Service Owner` or a role with `Microsoft.Communication/CommunicationServices/Write` for the identity.
- The service accepts the mail (`WaitUntil.Started`); delivery status is later (#353).
- The package references a current `Azure.Core` directly, so Dependabot keeps its security fixes coming.
- Not for development: use Mailpit (see [Moderato.Mail.Smtp](Moderato.Mail.Smtp.md)); acceptance uses this provider with `Moderato:Mail:Protection`.
- [Mail](../../dotnet-backend/references/mail.md) · [ADR-0070](../../../../../../docs/adr/0070-backend-mail.md)
