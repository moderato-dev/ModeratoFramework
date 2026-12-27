using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Contracts;
using Reservations.Application.Orders;

namespace Reservations.Api.Orders;

public sealed class CountTenantsToCorrectEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/platform/settings/orders/tenants-to-correct",
            (
                [FromQuery] int? maxSeatsPerOrder,
                [FromQuery] int highestMaxSeatsPerOrder,
                [FromServices] CountTenantsToCorrectHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new CountTenantsToCorrectQuery(new()
                    {
                        MaxSeatsPerOrder = maxSeatsPerOrder,
                        HighestMaxSeatsPerOrder = highestMaxSeatsPerOrder,
                    }),
                    cancellationToken).ToOk(
                    error => error switch
                    {
                        SettingsErrors.Invalid e => Problems.Validation(e, nameof(maxSeatsPerOrder)),
                        SettingsErrors.OutsideLimit e => Problems.Validation(e, nameof(maxSeatsPerOrder)),
                        SettingsErrors.LimitWidened e => Problems.Validation(e, nameof(highestMaxSeatsPerOrder)),
                        _ => Problems.From(error),
                    }))
           .WithName("CountTenantsToCorrect")
           .WithSummary("Counts the tenants whose value no longer fits; takes the values of the change.")
           .RequireAuthorization(ReservationsPermissions.SettingsManagePlatform)
           .SkipTenantResolution()
           .Produces<TenantsToCorrectResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
