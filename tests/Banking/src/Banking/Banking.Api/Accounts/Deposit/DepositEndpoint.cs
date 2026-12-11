using Banking.Application.Accounts.Deposit;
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
using Moderato.Results;

namespace Banking.Api.Accounts.Deposit;

/// <summary><c>POST /banking/accounts/{accountId}/deposits</c>: deposits money. Idempotent with an <c>Idempotency-Key</c>.</summary>
public sealed class DepositEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/accounts/{accountId}/deposits", HandleAsync)
           .WithName("Deposit")
           .WithSummary("Deposits money into an account.")
           .RequireAuthorization(BankingPermissions.AccountsTransact)
           .RequireIdempotencyKey()
           .Audited("audit.accounts.deposited", (MoneyRequest request) => new() { ["amount"] = request.Amount })
           .Produces<BalanceResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        AccountId accountId, MoneyRequest request, DepositHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(accountId, request, cancellationToken)).Match(
            ok => TypedResults.Ok(ok),
            error => error switch
            {
                InvalidAmountError e => problems.Validation(e, nameof(MoneyRequest.Amount)),
                AccountNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                AccountClosedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
