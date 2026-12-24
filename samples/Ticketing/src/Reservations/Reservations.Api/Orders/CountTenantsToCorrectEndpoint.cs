using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders;

namespace Reservations.Api.Orders;

public sealed class CountTenantsToCorrectEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/platform/settings/orders/tenants-to-correct",
            (
                [FromQuery] int highestMaxSeatsPerOrder,
                [FromServices] CountTenantsToCorrectHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(highestMaxSeatsPerOrder, cancellationToken).ToOk(
                    error => error switch
                    {
                        SettingsErrors.LimitWidened e => Problems.Validation(e, nameof(highestMaxSeatsPerOrder)),
                        _ => Problems.From(error),
                    }))
           .WithName("CountTenantsToCorrect")
           .WithSummary("Counts the tenants whose value would be above a new limit.")
           .RequireAuthorization(ReservationsPermissions.SettingsManagePlatform)
           .SkipTenantResolution()
           .Produces<TenantsToCorrectResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
