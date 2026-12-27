using System.ComponentModel;
using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Queries;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Application.Contracts;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Mcp;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Api.Accounts;

// <snippet:account-tools>
// A tool is a thin adapter to one use case, the one its endpoint calls too: no rule of its own.
[McpServerToolType]
public sealed class AccountTools(
    CustomerAccountsHandler customerAccounts,
    OpenAccountHandler openAccount
)
{
    [McpServerTool]
    [Description("Lists the accounts of one customer, oldest first.")]
    [Authorize(Policy = BankingPermissions.AccountsRead)]
    public Task<Result<PagedResult<AccountListItem>, CustomerErrors.NotFound>> FindAccounts(
        CustomerId customerId,
        CustomerAccountsQuery query,
        CancellationToken cancellationToken) =>
        customerAccounts.HandleAsync(new ListCustomerAccountsQuery(customerId, query), cancellationToken);

    [McpServerTool]
    [Description("Opens an account for a customer. A customer has a maximum number of open accounts.")]
    [Authorize(Policy = BankingPermissions.AccountsOpen)]
    public Task<Result<OpenAccountResponse, OpenAccountError>> OpenAccount(
        CustomerId customerId,
        OpenAccountRequest request,
        CancellationToken cancellationToken) =>
        openAccount.HandleAsync(new OpenAccountCommand(customerId, request), cancellationToken)
            .WithArgument(error => error is AccountErrors.InvalidName ? "request.name" : null);
}
// </snippet:account-tools>
