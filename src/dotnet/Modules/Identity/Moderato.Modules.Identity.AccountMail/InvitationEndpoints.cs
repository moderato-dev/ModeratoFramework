using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Contracts;
using Moderato.Modules.Identity.Api;
using Moderato.Modules.Identity.Contracts;
using Moderato.ServiceDefaults;

namespace Moderato.Modules.Identity.AccountMail;

internal static class InvitationEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        MapAdministration(app);
        app.MapPost("/account/invitation",
            ([FromBody] OpenInvitationRequest request, [FromServices] AcceptInvitations handler,
             HttpContext context, CancellationToken cancellationToken) =>
                handler.OpenAsync(request.Token, context, cancellationToken).ToOk())
           .WithName("OpenInvitation")
           .WithSummary("What the page of an invitation shows, and how the person goes on; same answer for any link "
               + "that does not work.")
           .AllowAnonymous()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Produces<OpenInvitationResponse>()
           .ProducesValidationProblem();
        app.MapPost("/account/invitation/accept",
            ([FromBody] AcceptInvitationRequest request, [FromServices] AcceptInvitations handler,
             CancellationToken cancellationToken) =>
                handler.AcceptAsync(request, cancellationToken).ToNoContent(error => error switch
                {
                    NewPasswordRefusedError e => Problems.Validation(e, nameof(AcceptInvitationRequest.NewPassword)),
                    _ => Problems.From(error),
                }))
           .WithName("AcceptInvitation")
           .WithSummary("Accepts an invitation with a new local account; with a provider the sign-in accepts it.")
           .AllowAnonymous()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.invitation-accepted")
           .ProducesValidationProblem();
    }

    private static void MapAdministration(IEndpointRouteBuilder app)
    {
        app.MapGetAndHead("/invitations",
            ([AsParameters] PageRequest page, [FromServices] ManageInvitations handler,
             CancellationToken cancellationToken) => handler.ListAsync(page, cancellationToken))
           .WithName("ListInvitations")
           .WithSummary("Lists the open and expired invitations, the last one sent first.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersInvite)
           .ProducesValidationProblem();
        app.MapGetAndHead("/invitations/choices",
            ([FromServices] ManageInvitations handler, CancellationToken cancellationToken) =>
                handler.GetChoicesAsync(cancellationToken))
           .WithName("GetInvitationChoices")
           .WithSummary("The roles the signed-in user can invite with.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersInvite);
        app.MapPost("/invitations",
            ([FromBody] InviteUserRequest request, [FromServices] ManageInvitations handler, HttpRequest http,
             CancellationToken cancellationToken) =>
                handler.InviteAsync(request, http, cancellationToken).ToNoContent())
           .WithName("InviteUser")
           .WithSummary("Mails a person a link that works once and gives the roles.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersInvite)
           .Audited("audit.identity.invitation-sent")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        app.MapPost("/invitations/{invitationId:guid}/send-again",
            ([FromRoute] Guid invitationId, [FromServices] ManageInvitations handler, HttpRequest http,
             CancellationToken cancellationToken) =>
                handler.SendAgainAsync(invitationId, http, cancellationToken).ToNoContent())
           .WithName("SendInvitationAgain")
           .WithSummary("Mails a new link, with a new expiry date; the old link stops.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersInvite)
           .Audited("audit.identity.invitation-sent-again")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        app.MapDelete("/invitations/{invitationId:guid}",
            ([FromRoute] Guid invitationId, [FromServices] ManageInvitations handler,
             CancellationToken cancellationToken) =>
                handler.WithdrawAsync(invitationId, cancellationToken).ToNoContent())
           .WithName("WithdrawInvitation")
           .WithSummary("Withdraws an invitation: its link stops.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersInvite)
           .Audited("audit.identity.invitation-withdrawn")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
