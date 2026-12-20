using Banking.Application.Accounts.OpenAccount;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Accounts.OpenAccount;

// <snippet:open-account-endpoint>
/// <summary><c>POST /api/banking/customers/{customerId}/accounts</c>: opens an account. Idempotent with an <c>Idempotency-Key</c>.</summary>
public sealed class OpenAccountEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/accounts",
            ([FromRoute] CustomerId customerId, [FromBody] OpenAccountRequest request, [FromServices] OpenAccountHandler handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(customerId, request, cancellationToken).ToCreated(
                    "GetAccount",
                    ok => new { accountId = ok.AccountId },
                    error => error switch
                    {
                        InvalidAccountNameError e => Problems.Validation(e, nameof(OpenAccountRequest.Name)),   // the boundary names the field
                        _ => Problems.From(error),   // every other error by its kind: NotFoundError 404, RuleViolationError 422
                    }))
           .WithName("OpenAccount")
           .WithSummary("Opens a new bank account for a customer.")
           .RequireAuthorization(BankingPermissions.AccountsOpen)
           .RequireIdempotencyKey()
           .Audited("audit.accounts.opened", (OpenAccountRequest request) => new() { ["accountName"] = request.Name })
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
// </snippet:open-account-endpoint>
