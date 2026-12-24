# Example: tests

Source: `tests/Banking/src/Banking/Banking.Domain.Tests` and `Banking.IntegrationTests`. Domain tests need nothing; integration tests need SQL Server ([integration-tests.md](../../dotnet-testing/references/integration-tests.md)).

## Domain tests (`Banking.Domain.Tests`): class + test names read as a specification
<!-- snippet: stored-customers opening-an-account-domain -->
```csharp
// Banking.Domain.Tests/StoredCustomers.cs — a stored aggregate to build on; add a factory per state you need.
internal static class StoredCustomers
{
    public static readonly CustomerId Id = new(7);

    public static Customer Active(string? onlineBankingUserId = null) =>
        Customer.FromStorage(
            Id,
            CustomerName.From("Ada Lovelace"),
            onlineBankingUserId,
            isBlocked: false,
            primaryAccount: null,
            version: 1);
}

// Banking.Domain.Tests/Accounts/OpeningAnAccount.cs
public sealed class OpeningAnAccount
{
    private const int Maximum = 3;
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero));
    private static readonly AccountName Savings = AccountName.Create("Holiday savings").AssertSuccess();

    // … A_customer_opens_an_empty_account_with_the_default_withdrawal_limit

    [Fact]
    public void Opening_raises_AccountOpened_marking_the_first_account()
    {
        var first = Account.Open(StoredCustomers.Active(), openAccounts: 0, Maximum, Savings, Time).AssertSuccess();
        var second = Account.Open(StoredCustomers.Active(), openAccounts: 1, Maximum, Savings, Time).AssertSuccess();

        var opened = first.AssertRaised<AccountOpened>();
        Assert.Equal(
            (first.Id, StoredCustomers.Id, Savings, Time.GetUtcNow(), true),
            (opened.AccountId, opened.CustomerId, opened.Name, opened.OpenedAt, opened.IsFirstAccount));
        Assert.False(second.AssertRaised<AccountOpened>().IsFirstAccount);
    }

    [Fact]
    public void A_blocked_customer_cannot_open_an_account()
    {
        var customer = StoredCustomers.Active();
        customer.Block();

        var error = Account.Open(customer, openAccounts: 0, Maximum, Savings, Time)
            .AssertFailure().Is<CustomerErrors.Blocked>();

        Assert.Equal(StoredCustomers.Id, error.CustomerId);
    }

    // … the maximum of open accounts, time-ordered IDs
}
```
Helpers (`Moderato.Testing`): `AssertSuccess()`, `AssertFailure().Is<TCase>()`, `AssertRaised<TEvent>()`, `AssertNoEventsRaised()`. No FluentAssertions, no mocks of domain types; fakes for ports.

## Integration tests (`Banking.IntegrationTests`): one row per scenario
<!-- snippet: opening-an-account-integration -->
```csharp
// Banking.IntegrationTests/Accounts/OpeningAnAccount.cs — the fixture gives each class its own migrated database.
[Trait("Category", "slow")]
public sealed class OpeningAnAccount(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // … the happy path with its Location, a validation problem on the field

    [Fact]
    public async Task The_maximum_of_open_accounts_is_a_business_rule_translated_for_the_caller()
    {
        using var teller = api.Teller(); // tenant Acme, every permission except read-own
        var customerId = await teller.RegisterCustomerAsync("Margaret Hamilton");
        for (var i = 1; i <= 5; i++)
            await teller.OpenAccountAsync(customerId, $"Account {i}");
        teller.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-BE");

        using var response = await teller.PostAsync(
            $"/api/banking/customers/{customerId}/accounts",
            new OpenAccountRequest { Name = "Sixth" });

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "accounts.max-reached");
        Assert.Equal((5, 6), (problem.GetParameter<int>("maximum"), problem.GetParameter<int>("actual")));
        Assert.Equal("Een klant kan hoogstens 5 open rekeningen hebben.", problem.Detail);
    }

    // … blocked customer, other tenant, idempotency, outbox envelope, authorization: the table below
}
```
|Scenario|Banking test|
|-|-|
|Happy path, `Location`|`OpeningAnAccount.A_teller_opens_an_account_and_finds_it_at_its_Location`|
|Validation 400|`…A_name_that_is_not_valid_is_a_validation_problem_on_the_field`|
|Rule 422 translated|`…The_maximum_of_open_accounts_is_a_business_rule_translated_for_the_caller`|
|Other tenant 404|`…Another_tenants_customer_does_not_exist`|
|Idempotency|`MovingMoney.A_deposit_sent_twice_with_the_same_key_moves_the_money_once`|
|409 save conflict|`ChangingAnAccount.A_change_saved_by_someone_else_between_load_and_save_is_a_409_conflict` (`api.ConcurrentWrites.Before(accountId)`: app fixture code, [integration-tests.md](../../dotnet-testing/references/integration-tests.md); `InterleavingAccountRepository` saves a concurrent deposit between load and save; deterministic, no timing)|
|412 / 428|`ChangingAnAccount.Renaming_with_a_stale_version_is_412_and_without_If_Match_428`|
|ETag, 304, HEAD|`ReadingAnAccount.*`|
|PATCH|`ChangingAnAccount.A_failing_test_in_the_patch_is_a_409_naming_the_field_and_changes_nothing`|
|Outbox envelope|`…Opening_publishes_AccountOpened_with_tenant_trace_and_audit_scope` (`api.Database.ReadOutboxAsync("banking", type, ct)` from `Moderato.Testing.Integration`, before the relay)|
|Audit|`ChangingAnAccount.A_rename_is_audited_in_its_scope_with_the_old_and_the_new_name`|
|Authorization|`…Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized`|
|Leakage|`RegisteringACustomer.When_the_screening_fails_the_caller_gets_a_generic_500_with_a_trace_id_and_no_details`|

## Flow tests (`Flows/`): relay and jobs run by hand on a fake clock
<!-- snippet: relay-and-jobs -->
```csharp
// Banking.IntegrationTests/Flows/WelcomingANewCustomer.cs
await api.RelayAsync(Cancellation); // every module's outbox to its subscribers
await api.Jobs.AdvanceAsync(
    TimeSpan.FromDays(AccountConstants.WelcomeBonusDelayInDays) - TimeSpan.FromMinutes(1),
    api.Time.Advance,
    Cancellation);
var beforeTheWeek = await teller.GetJsonAsync($"/api/banking/accounts/{accountId}");
await api.Jobs.AdvanceAsync(TimeSpan.FromMinutes(1), api.Time.Advance, Cancellation);
```
`RelayAsync`, `Jobs`, `Services` come from `ModuleFixture`. Flows across modules: `tests/<App>.FlowTests`. `WelcomingANewCustomer`: account opened → outbox → `RecordAccountOpened` → welcome-bonus job a week later; the same event twice is `Duplicate` (`IMessagePump.DeliverAsync`); an event about an unknown customer is rejected to the dead letters. `RunningTheRecurringJobs`: one summary per tenant.
