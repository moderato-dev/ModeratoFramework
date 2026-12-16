using Banking.Application.Accounts.Withdraw;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Accounts.Withdraw;

/// <summary><c>POST /api/banking/accounts/{accountId}/withdrawals</c>: withdraws money. Idempotent with an <c>Idempotency-Key</c>.</summary>
public sealed class WithdrawEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/accounts/{accountId}/withdrawals", HandleAsync)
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

    private static async Task<IResult> HandleAsync(
        AccountId accountId, MoneyRequest request, WithdrawHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(accountId, request, cancellationToken)).Match(
            ok => TypedResults.Ok(ok),
            error => error switch
            {
                InvalidAmountError e => problems.Validation(e, nameof(MoneyRequest.Amount)),
                _ => problems.From(error),
            });
}
