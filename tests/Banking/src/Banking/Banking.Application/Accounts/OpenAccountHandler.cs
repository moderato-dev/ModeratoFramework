using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Microsoft.Extensions.Options;
using Moderato.Results;

namespace Banking.Application.Accounts;

// <snippet:open-account-handler>
// coordinates only: check input, load, call the aggregate, save.
public sealed class OpenAccountHandler(
    ICustomerRepository customers,
    IAccountRepository accounts,
    IOptionsSnapshot<AccountLimitSettings> limits,
    TimeProvider time
)
{
    public async Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
        CustomerId customerId, OpenAccountRequest request, CancellationToken cancellationToken)
    {
        var name = AccountName.Create(request.Name);
        if (name.IsFailure)
            return (OpenAccountError)name.Error;

        var customer = await customers.GetAsync(customerId, cancellationToken);
        if (customer is null)
            return (OpenAccountError)new CustomerErrors.NotFound(customerId);

        var openAccounts = await accounts.CountOpenAsync(customerId, cancellationToken);
        var opened = Account.Open(
            customer, openAccounts, limits.Value.MaxAccountsPerCustomer, name.Value, time);
        if (opened.IsFailure)
            return (OpenAccountError)opened.Error;   // widening operator on the union

        var saved = await accounts.SaveAsync(opened.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new account cannot conflict: its ID is new.")
            : new OpenAccountResponse { AccountId = opened.Value.Id };
    }
}
// </snippet:open-account-handler>
