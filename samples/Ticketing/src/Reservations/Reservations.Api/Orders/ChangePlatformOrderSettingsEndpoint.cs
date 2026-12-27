using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;

namespace Reservations.Api.Orders;

public sealed class ChangePlatformOrderSettingsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/platform/settings/orders",
            (
                [FromBody] ChangePlatformOrderSettingsRequest request,
                [FromServices] ChangePlatformOrderSettingsHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToNoContent(
                    error => error switch
                    {
                        SettingsErrors.Invalid e => Problems.Validation(e, nameof(request.MaxSeatsPerOrder)),
                        SettingsErrors.OutsideLimit e => Problems.Validation(e, nameof(request.MaxSeatsPerOrder)),
                        SettingsErrors.LimitWidened e => Problems.Validation(
                            e,
                            nameof(request.HighestMaxSeatsPerOrder)),
                        _ => Problems.From(error),
                    }))
           .WithName("ChangePlatformOrderSettings")
           .WithSummary("Changes the default order settings of every tenant, and what a tenant may set.")
           .RequireAuthorization(ReservationsPermissions.SettingsManagePlatform)
           .SkipTenantResolution()
           .Audited("audit.order-settings.changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
