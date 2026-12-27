using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;

namespace Banking.Api.Accounts;

// <snippet:open-account-endpoint>
public sealed class OpenAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/accounts",
            (
                [FromRoute] CustomerId customerId,
                [FromBody] OpenAccountRequest request,
                [FromServices] OpenAccountHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new OpenAccountCommand(customerId, request), cancellationToken).ToCreated(
                    "GetAccount",
                    ok => new { accountId = ok.AccountId },
                    error => error switch
                    {
                        // the boundary names the field
                        AccountErrors.InvalidName e => Problems.Validation(e, nameof(OpenAccountRequest.Name)),
                        // every other error by its kind: NotFoundError 404, RuleViolationError 422
                        _ => Problems.From(error),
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
