using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Microsoft.Extensions.Options;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

// <snippet:open-account-handler>
// coordinates only: check input, load, call the aggregate, save.
public sealed record OpenAccountCommand(CustomerId CustomerId, OpenAccountRequest Request);

public sealed class OpenAccountHandler(
    ICustomerRepository customers,
    IAccountRepository accounts,
    IOptionsSnapshot<AccountLimitSettings> limits,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<OpenAccountCommand, Result<OpenAccountResponse, OpenAccountError>>
{
    public async Task<Result<OpenAccountResponse, OpenAccountError>> HandleAsync(
        OpenAccountCommand command,
        CancellationToken cancellationToken)
    {
        var name = AccountName.Create(command.Request.Name);
        if (name.IsFailure)
            return name.Failure;

        var customer = await customers.GetAsync(command.CustomerId, cancellationToken);
        if (customer is null)
            return new CustomerErrors.NotFound(command.CustomerId);

        var openAccounts = await accounts.CountOpenAsync(command.CustomerId, cancellationToken);
        var opened = Account.Open(
            customer, openAccounts, limits.Value.MaxAccountsPerCustomer, name.Value, time);
        if (opened.IsFailure)
            return opened.Failure;

        using var audit = audits.Begin("audit.accounts.opened", ("accountName", opened.Value.Name.Value));

        var saved = await accounts.SaveAsync(opened.Value, cancellationToken);
        return saved.IsFailure
            ? throw new InvalidOperationException("A new account cannot conflict: its ID is new.")
            : new OpenAccountResponse { AccountId = opened.Value.Id };
    }
}
// </snippet:open-account-handler>
