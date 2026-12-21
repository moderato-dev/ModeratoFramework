# Moderato.Testing

xUnit `Assert` extensions for domain tests: raised events and `Result` outcomes. Deliberately small; no FluentAssertions, no Bogus (integration tests only).

## Install
1. `<PackageReference Include="Moderato.Testing" />` (or via `Moderato.Layer.Testing`)
2. `using Moderato.Testing;`

## Use
```csharp
var account = new Account();
account.Open("Savings");

var opened = account.AssertRaised<AccountOpened>();   // exactly one AccountOpened; others ignored
Assert.Equal("Savings", opened.Name);

new Account().AssertNoEventsRaised();
```

```csharp
// success: returns the value; on failure the message shows the actual error
var account = customer.OpenAccount(name, time).AssertSuccess();

// failure: names the expected case, returns it (the error itself, or the case inside a union, also nested)
var error = customer.OpenAccount(name, time).AssertFailure().Is<AccountErrors.MaxReached>();
Assert.Equal(5, error.Maximum);
```

|Helper|Meaning|
|-|-|
|`AssertRaised<TEvent>(this AggregateRoot)`|Fails unless exactly one `TEvent` was raised; returns it|
|`AssertNoEventsRaised(this AggregateRoot)`|Fails if any event was raised|
|`AssertSuccess()` on `Result<T, TError>`|Fails on a failure (message: the error); returns the value|
|`AssertSuccess()` on `Result<TError>`|Fails on a failure (message: the error)|
|`AssertFailure()` on both result types|Fails on a success; returns a `FailureAssertion` (`Actual`)|
|`FailureAssertion.Is<TCase>()`|Fails unless the error is a `TCase` (message: expected vs actual); returns it|

- Why `AssertFailure().Is<TCase>()` and not `AssertFailure<TCase>()`: C# cannot infer the result's type arguments while the caller names only the case, and a C# 14 extension block hides a generic method called with explicit type arguments (compiler limitation, .NET 11 preview SDK). Revisit when the compiler allows it.
- Unwrapping uses `DomainError.From`, so a result with a non-`DomainError` error type is an argument error, not a failed assertion.

## Not here
- Time: use `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`) directly; no wrapper needed.
- Builders: one per aggregate in the test project; a base class would not remove repetition.
- Architecture rules: [Moderato.Testing.Architecture](Moderato.Testing.Architecture.md).

## Rules
- [Testing skill](../../dotnet-testing/SKILL.md)
- [Example: tests](../../dotnet-backend/references/example-tests.md)
