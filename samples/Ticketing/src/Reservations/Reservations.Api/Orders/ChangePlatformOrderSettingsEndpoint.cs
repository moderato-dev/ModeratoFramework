using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Settings.Abstractions;
using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.Orders;

namespace Reservations.Api.Orders;

public sealed class ChangePlatformOrderSettingsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/platform/settings/orders",
            (
                [FromBody] ChangeOrderSettingsRequest request,
                [FromServices] ChangeOrderSettingsHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(SettingLayer.Platform, request, cancellationToken).ToNoContent(
                    error => error switch
                    {
                        SettingsErrors.Invalid e => Problems.Validation(e, nameof(request.MaxSeatsPerOrder)),
                        _ => Problems.From(error),
                    }))
           .WithName("ChangePlatformOrderSettings")
           .WithSummary("Changes the default order settings of every tenant.")
           .RequireAuthorization(ReservationsPermissions.SettingsManagePlatform)
           .SkipTenantResolution()
           .Audited("audit.order-settings.changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
