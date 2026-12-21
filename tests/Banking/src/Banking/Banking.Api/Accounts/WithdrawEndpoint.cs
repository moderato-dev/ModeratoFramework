using Banking.Application.Accounts;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Accounts;

/// <summary>
/// <c>POST /api/banking/accounts/{accountId}/withdrawals</c>: withdraws money. Idempotent with an
/// <c>Idempotency-Key</c>.
/// </summary>
public sealed class WithdrawEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/accounts/{accountId}/withdrawals",
            ([FromRoute] AccountId accountId, [FromBody] MoneyRequest request, [FromServices] WithdrawHandler handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(accountId, request, cancellationToken).ToOk(error => error switch
                {
                    AccountErrors.InvalidAmount e => Problems.Validation(e, nameof(MoneyRequest.Amount)),
                    _ => Problems.From(error),
                }))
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
