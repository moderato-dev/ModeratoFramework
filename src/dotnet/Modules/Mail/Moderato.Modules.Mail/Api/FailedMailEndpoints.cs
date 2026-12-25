using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;
using Moderato.Modules.Mail.Application;

namespace Moderato.Modules.Mail.Api;

internal sealed class ListFailedMailsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/failed",
            async ([AsParameters] PageRequest page, [FromServices] IFailedMails failed,
             CancellationToken cancellationToken) =>
                TypedResults.Ok(await failed.ListAsync(page, cancellationToken).ConfigureAwait(false)))
           .WithName("ListFailedMails")
           .WithSummary("Lists the mails that failed after all attempts: type, time and error, never the content.")
           .RequireAuthorization(MailPermissions.ManageFailed)
           .ProducesValidationProblem();
}

internal sealed class SendFailedMailAgainEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/failed/{id:guid}/send-again",
            async ([FromRoute] Guid id, [FromServices] IFailedMails failed, CancellationToken cancellationToken) =>
                await failed.SendAgainAsync(id, cancellationToken).ConfigureAwait(false)
                    ? Microsoft.AspNetCore.Http.Results.NoContent()
                    : Microsoft.AspNetCore.Http.Results.NotFound())
           .WithName("SendFailedMailAgain")
           .WithSummary("Sends a failed mail again, with the current text.")
           .RequireAuthorization(MailPermissions.ManageFailed);
}

internal sealed class DeleteFailedMailEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapDelete("/failed/{id:guid}",
            async ([FromRoute] Guid id, [FromServices] IFailedMails failed, CancellationToken cancellationToken) =>
                await failed.DeleteAsync(id, cancellationToken).ConfigureAwait(false)
                    ? Microsoft.AspNetCore.Http.Results.NoContent()
                    : Microsoft.AspNetCore.Http.Results.NotFound())
           .WithName("DeleteFailedMail")
           .WithSummary("Deletes a failed mail.")
           .RequireAuthorization(MailPermissions.ManageFailed);
}
