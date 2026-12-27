using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;

namespace Reservations.Api.Orders;

public sealed class ChangeOrderSettingsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/settings/orders",
            (
                [FromBody] ChangeOrderSettingsRequest request,
                [FromServices] ChangeOrderSettingsHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToNoContent(
                    error => error switch
                    {
                        SettingsErrors.Invalid e => Problems.Validation(e, nameof(request.MaxSeatsPerOrder)),
                        SettingsErrors.OutsideLimit e => Problems.Validation(e, nameof(request.MaxSeatsPerOrder)),
                        _ => Problems.From(error),
                    }))
           .WithName("ChangeOrderSettings")
           .WithSummary("Changes the order settings of this tenant.")
           .RequireAuthorization(ReservationsPermissions.SettingsManageTenant)
           .Audited("audit.order-settings.changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
