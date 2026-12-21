using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Results;

namespace Banking.Application.Accounts;

// <snippet:open-account-handler>
// coordinates only: check input, load, call the aggregate, save.
/// <summary>
/// Opens an account. The rule needs the customer (blocked?) and its open accounts, read in the same use case. Two concurrent
/// opens can both pass the count: the maximum is a business limit, not a hard invariant, so the account is its own aggregate
/// and no customer-wide lock is taken (see the reference's README for the trade-off).
/// </summary>
public sealed class OpenAccountHandler(
    ICustomerRepository customers,
    IAccountRepository accounts,
    TimeProvider time
)
{
    /// <summary>Opens the account.</summary>
    /// <param name="customerId">The holder.</param>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The new account's ID, or why it cannot be opened.</returns>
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
        var opened = Account.Open(customer, openAccounts, name.Value, time);
        if (opened.IsFailure)
            return (OpenAccountError)opened.Error;   // widening operator on the union

        var saved = await accounts.SaveAsync(opened.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new account cannot conflict: its ID is new.")
            : new OpenAccountResponse { AccountId = opened.Value.Id };
    }
}
// </snippet:open-account-handler>
