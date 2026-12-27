using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Platform.Application;
using Moderato.Modules.Platform.Contracts.Queries;
using Moderato.Modules.Platform.Contracts.Responses;
using Moderato.Modules.Platform.Contracts;

namespace Moderato.Modules.Platform.Api;

internal sealed class SearchDeadLettersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/dead-letters",
            async ([FromBody] DeadLettersQuery query, [FromServices] SearchDeadLetters handler,
                   CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("SearchDeadLetters")
           .WithSummary("Lists the dead messages and jobs, never their content.")
           .RequireAuthorization(PlatformPermissions.DeadLettersRead);
}

internal sealed class ViewDeadLetterContentEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/dead-letters/content",
            ([FromBody] DeadLetterRef reference, [FromServices] ViewDeadLetterContent handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new ViewDeadLetterContentQuery(reference), cancellationToken).ToOk())
           .WithName("ViewDeadLetterContent")
           .WithSummary("Shows the content of one dead letter. Needs its own permission; every view is audited.")
           .RequireAuthorization(PlatformPermissions.DeadLettersContent)
           .Produces<DeadLetterContentResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class ReplayDeadLetterEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/dead-letters/replay",
            ([FromBody] DeadLetterRef reference, [FromServices] ReplayDeadLetter handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new ReplayDeadLetterCommand(reference), cancellationToken).ToNoContent())
           .WithName("ReplayDeadLetter")
           .WithSummary("Delivers a dead message or runs a dead job again, in its own tenant. Only in the app.")
           .RequireAuthorization(PlatformPermissions.DeadLettersReplay)
           .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class DiscardDeadLetterEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/dead-letters/discard",
            ([FromBody] DeadLetterRef reference, [FromServices] DiscardDeadLetter handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new DiscardDeadLetterCommand(reference), cancellationToken).ToNoContent())
           .WithName("DiscardDeadLetter")
           .WithSummary("Removes a dead message or job for good. Only in the app.")
           .RequireAuthorization(PlatformPermissions.DeadLettersDiscard)
           .ProducesProblem(StatusCodes.Status404NotFound);
}
