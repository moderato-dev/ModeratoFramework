# Critical actions stay in the app (ADR-0067)
An AI client may do much for a user, but a critical action is done by a person, in the app. The app decides which ones; of its own use cases the framework marks only inviting people. In doubt: ask the owner of the app.

## Recognise one
Ask for every use case that changes something. One yes is enough to propose it to the owner.
|Question|Example|
|-|-|
|Does money leave, or an obligation start?|Refund, pay out, sign a contract|
|Can nobody undo it in the app?|Delete a tenant, erase a person's data|
|Does it give access or rights?|Assign a role, invite an administrator, make a key|
|Does it reach many people outside at once?|Mail to all customers, cancel a performance|
|Does it run or destroy stored work of another tenant?|Replay or discard a dead letter (`Moderato.Modules.Platform`)|

Not critical by itself: confirming or approving. That is a tool with a permission in a group of its own, `decide` (the app's choice).

## Mark it
```csharp
// Ticketing, Payments.Application: the refund is paid back at once, and nobody can take it back
[OnlyInApp]
public sealed class RefundPaymentHandler(IPaymentRepository payments) { … }
```
|What the mark does|Where|
|-|-|
|No tool or resource uses the handler|Convention test `OnlyInAppUseCasesStayInTheApp()`|
|An endpoint with the handler takes no access token, of any application: 401. With `AcceptAccessToken()` on it the endpoints fail on the first request|Runtime, and the same convention test|

- In the app, ask the person to sign in again first: `RequireRecentSignIn(maxAge)` on the endpoint ([sign-in requirements](../../../../moderato-dotnet/skills/packages/references/Moderato.AspNetCore.Bff.SignInRequirements.md)).
- The mark is on the use case (`Moderato.Authorization`), not on the permission: the user keeps the permission, in the app.
- Also closed for API clients. Must a program of your own do it: leave out the mark, and give the permission only to a group that application has.

## Give a link instead
```csharp
[McpServerTool(ReadOnly = true), Description("A refund is only possible in the app. Answers with the page to open.")]
[Authorize(Policy = PaymentsPermissions.Refund)]
public Task<InAppAction> RefundPayment(CancellationToken cancellationToken) =>
    links.DoInAppAsync("Find the payment and choose Refund.", "/backoffice/payments", cancellationToken);   // AppLinks
```
- The page as in the app's routes; `AppLinks` adds the tenant and unit of the call ([Moderato.AspNetCore.Mcp](../../../../moderato-dotnet/skills/packages/references/Moderato.AspNetCore.Mcp.md#only-in-the-app)).
- `ReadOnly = true`: the tool itself changes nothing.
- Without such a tool the action is simply unknown to the AI; that is fine too.
