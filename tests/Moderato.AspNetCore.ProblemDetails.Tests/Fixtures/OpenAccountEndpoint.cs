using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.Results;

namespace Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;

// As example-application-api.md writes it: every error mapped explicitly; a missing arm is CS8509, a build error.
public static class OpenAccountEndpoint
{
    public static RouteHandlerBuilder Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId:long}/accounts", HandleAsync)
           .WithName("OpenAccount")
           .Produces<OpenAccountResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(404).ProducesProblem(409).ProducesProblem(422);

    private static async Task<IResult> HandleAsync(long customerId, OpenAccountRequest request,
        OpenAccountHandler handler, IProblemFactory problems, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(customerId, request, cancellationToken);
        return result.Match(
            ok => TypedResults.Created($"/banking/accounts/{ok.AccountId}", ok),
            error => error switch
            {
                InvalidAccountNameError e => problems.Validation(e, nameof(OpenAccountRequest.Name)),
                CustomerNotFoundError e => problems.Create(e, 404),
                MaxAccountsReachedError e => problems.Create(e, 422),
                CustomerBlockedError e => problems.Create(e, 422),
                ConcurrencyConflictError e => problems.Create(e, 409),
            });
    }
}
