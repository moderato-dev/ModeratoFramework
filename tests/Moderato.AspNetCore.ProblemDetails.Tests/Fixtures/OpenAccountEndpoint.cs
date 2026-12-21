using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;

// As example-application-api.md writes it: the boundary names the field, every other error maps by its kind.
public static class OpenAccountEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/accounts/{accountId:guid}", ([FromRoute] Guid accountId) => TypedResults.Ok(accountId))
           .WithName("GetAccount");
        return app.MapPost("/customers/{customerId:long}/accounts", (
                [FromRoute] long customerId,
                [FromBody] OpenAccountRequest request,
                [FromServices] OpenAccountHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(customerId, request, cancellationToken).ToCreated(
                    "GetAccount",
                    ok => new { accountId = ok.AccountId },
                    error => error switch
                    {
                        InvalidAccountNameError e => Problems.Validation(e, nameof(OpenAccountRequest.Name)),
                        _ => Problems.From(error),
                    }))
           .WithName("OpenAccount")
           .Produces<OpenAccountResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(404).ProducesProblem(409).ProducesProblem(422);
    }
}
