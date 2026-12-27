using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Application.Contracts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;

namespace Banking.Api.Accounts;

public sealed class WithdrawEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/accounts/{accountId}/withdrawals",
            ([FromRoute] AccountId accountId, [FromBody] MoneyRequest request, [FromServices] WithdrawHandler handler,
             CancellationToken cancellationToken) =>
                // <snippet:withdraw-errors>
                handler.HandleAsync(
                    new WithdrawCommand(accountId, request),
                    cancellationToken).ToOk(error => error switch
                {
                    AccountErrors.InvalidAmount e => Problems.Validation(e, nameof(MoneyRequest.Amount)),
                    AccountErrors.WithdrawalLimitExceeded e => Problems.From(e, nameof(MoneyRequest.Amount)),
                    _ => Problems.From(error),
                }))
           // </snippet:withdraw-errors>
           .WithName("Withdraw")
           .WithSummary("Withdraws money from an account.")
           .RequireAuthorization(BankingPermissions.AccountsTransact)
           .RequireIdempotencyKey()
           .Audited("audit.accounts.withdrawn", (MoneyRequest request) => new() { ["amount"] = request.Amount })
           .Produces<BalanceResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
