using Banking.Application.Accounts.OpenAccount;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Accounts.OpenAccount;

// <snippet:open-account-endpoint>
/// <summary><c>POST /banking/customers/{customerId}/accounts</c>: opens an account. Idempotent with an <c>Idempotency-Key</c>.</summary>
public sealed class OpenAccountEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/accounts", HandleAsync)
           .WithName("OpenAccount")
           .WithSummary("Opens a new bank account for a customer.")
           .RequireAuthorization(BankingPermissions.AccountsOpen)
           .RequireIdempotencyKey()
           .Audited("audit.accounts.opened", (OpenAccountRequest request) => new() { ["accountName"] = request.Name })
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        CustomerId customerId, OpenAccountRequest request, OpenAccountHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(customerId, request, cancellationToken)).Match(
            ok => TypedResults.Created($"/banking/accounts/{ok.AccountId}", ok),
            error => error switch   // exhaustive: an unmapped error is a build error
            {
                InvalidAccountNameError e => problems.Validation(e, nameof(OpenAccountRequest.Name)),
                CustomerNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                CustomerBlockedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                MaxAccountsReachedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
            });
}
// </snippet:open-account-endpoint>
