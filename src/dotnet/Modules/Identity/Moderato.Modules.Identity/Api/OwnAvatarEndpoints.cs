using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Files.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;

namespace Moderato.Modules.Identity.Api;

internal sealed class OwnAvatarEndpoints : IEndpoint
{
    private const string Path = "/account/avatar";

    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapFileUpload($"{Path}/upload", AccountPage.Avatar).RequireAuthorization();
        app.MapGet(Path,
            async ([FromServices] ManageOwnAvatar handler, CancellationToken cancellationToken) =>
                await handler.DownloadAsync(cancellationToken).ToFileResult())
           .WithName("DownloadOwnAvatar")
           .WithSummary("The avatar of the signed-in user.")
           .RequireAuthorization();
        app.MapGet($"{Path}/thumbnail",
            async ([FromServices] ManageOwnAvatar handler, CancellationToken cancellationToken) =>
                await handler.DownloadThumbnailAsync(cancellationToken).ToFileResult())
           .WithName("DownloadOwnAvatarThumbnail")
           .WithSummary("The small avatar of the signed-in user; 404 until it is made.")
           .RequireAuthorization();
        app.MapPut(Path,
            ([FromBody] SetOwnAvatarRequest request, [FromServices] ManageOwnAvatar handler,
             CancellationToken cancellationToken) =>
                handler.SetAsync(request.FileId, cancellationToken).ToNoContent())
           .WithName("SetOwnAvatar")
           .WithSummary("Uses an uploaded image as avatar of the signed-in user.")
           .RequireAuthorization()
           .Audited("audit.identity.own-avatar-changed")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        app.MapDelete(Path,
            ([FromServices] ManageOwnAvatar handler, CancellationToken cancellationToken) =>
                handler.RemoveAsync(cancellationToken).ToNoContent())
           .WithName("RemoveOwnAvatar")
           .WithSummary("Removes the avatar of the signed-in user.")
           .RequireAuthorization()
           .Audited("audit.identity.own-avatar-removed")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
