# Moderato.AspNetCore.Mail

The one-click unsubscribe endpoint of notification mails (RFC 8058, ADR-0070).

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Mail" />` in the host.
2. `app.MapMailUnsubscribe();` and register an `IMailUnsubscribeHandler` (the app or notification module switches mail off).

## Use
```csharp
app.MapMailUnsubscribe();   // POST /mail/unsubscribe?token=... (Moderato:Mail:UnsubscribePath)

public sealed class SwitchOffMail(IPreferences preferences) : IMailUnsubscribeHandler
{
    public Task UnsubscribeAsync(MailUnsubscription request, CancellationToken cancellationToken) =>
        request.Scope == MailUnsubscribeScope.ThisType
            ? preferences.SwitchOffAsync(request.Recipient, request.Template, cancellationToken)
            : preferences.SwitchOffAllOptionalAsync(request.Recipient, cancellationToken);
}
```

## Rules
- Anonymous POST, no page, sign-in or redirect; GET does nothing. 200, or 400 for a token that is not ours.
- The token is encrypted like a waiting mail (recipient, mail type, scope): it cannot be changed or reused for someone else.
- The app picks the scope: `Moderato:Mail:UnsubscribeScope` = `ThisType` (default) or `AllOptional`. The mail itself has a normal link to the preferences page.
- Only optional notifications (`Kind => Notification`, not `IsRequired`) get `List-Unsubscribe` and `List-Unsubscribe-Post`. Required notifications and transactional mail never do.
- The start fails when an optional notification type is registered without an `IMailUnsubscribeHandler`.
- [Mail](../../dotnet-backend/references/mail.md) · [ADR-0070](../../../../../../docs/adr/0070-backend-mail.md)
