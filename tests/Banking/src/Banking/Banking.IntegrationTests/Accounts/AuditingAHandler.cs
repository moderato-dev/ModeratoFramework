using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Results;
using Moderato.Testing;

namespace Banking.IntegrationTests.Accounts;

[Trait("Category", "slow")]
public sealed class AuditingAHandler(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private const string Renamed = "audit.accounts.renamed";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_call_without_a_request_is_audited()
    {
        var accountId = await OpenAsync();

        (await RenameAsync(accountId)).AssertSuccess();

        var record = await RenameRecordAsync(accountId);
        Assert.Null(record!.ParentScopeId);
        Assert.Contains("Moon fund", record.ScopeParameters.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_call_from_another_handler_nests_under_its_scope()
    {
        var accountId = await OpenAsync();
        using var outer = api.Services.GetRequiredService<IAuditScopeFactory>().Begin("audit.customers.registered");

        (await RenameAsync(accountId)).AssertSuccess();

        Assert.Equal(outer.Id.Value, (await RenameRecordAsync(accountId))!.ParentScopeId);
    }

    [Fact]
    public async Task A_save_that_fails_records_nothing()
    {
        var accountId = await OpenAsync();
        api.ConcurrentWrites.Before(accountId);

        (await RenameAsync(accountId)).AssertFailure();

        Assert.Null(await RenameRecordAsync(accountId));
    }

    private async Task<AccountId> OpenAsync()
    {
        using var teller = api.Teller();
        return await teller.OpenAccountAsync(await teller.RegisterCustomerAsync("Mary Jackson"), "Savings");
    }

    private Task<Result<AccountResponse, RenameAccountError>> RenameAsync(AccountId accountId) => api.InTenantAsync(
        BankingApi.Acme,
        services => services.GetRequiredService<RenameAccountHandler>().HandleAsync(
            new RenameAccountCommand(accountId, new RenameAccountRequest { Name = "Moon fund" }, ExpectedVersion: 1),
            Cancellation));

    // The concurrent write of the failing test is a record of its own: it changes the balance, not the name.
    private async Task<BankingDatabase.AuditRow?> RenameRecordAsync(AccountId accountId) =>
        (await BankingDatabase.ReadAuditTrailAsync(api.Database, accountId.ToString())).SingleOrDefault(
            record => record.ScopeKey == Renamed && record.Changes.EnumerateArray().Any(
                change => change.GetProperty("field").GetString() == "name"));
}
