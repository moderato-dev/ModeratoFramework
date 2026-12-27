using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;
using Reservations.Application.Contracts.DiscountCodes.Requests;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Application.Contracts;
using Reservations.Application.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Api.DiscountCodes;

public sealed class CreateDiscountCodeEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/discount-codes",
            (
                [FromBody] CreateDiscountCodeRequest request,
                [FromServices] CreateDiscountCodeHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToCreated(
                    "GetDiscountCode",
                    ok => new { discountCodeId = ok.DiscountCodeId },
                    error => error switch
                    {
                        DiscountCodeErrors.Invalid e => Problems.Validation(e, FieldOf(e.Problem)),
                        DiscountCodeErrors.NotAvailable e => Problems.From(
                            e,
                            nameof(CreateDiscountCodeRequest.Code)),
                        _ => Problems.From(error),
                    }))
           .WithName("CreateDiscountCode")
           .WithSummary(
               "Creates a discount code: percentage, validity, maximum of redemptions, optionally for one performance.")
           .RequireAuthorization(ReservationsPermissions.DiscountsManage)
           .RequireIdempotencyKey()
           .Audited(
               "audit.discount-codes.created",
               (CreateDiscountCodeRequest request) => new() { ["code"] = request.Code })
           .Produces<CreateDiscountCodeResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);

    private static string FieldOf(DiscountCodeDefinitionProblem problem) => problem switch
    {
        DiscountCodeDefinitionProblem.PercentageOutOfRange => nameof(CreateDiscountCodeRequest.Percentage),
        DiscountCodeDefinitionProblem.ValidityInvalid => nameof(CreateDiscountCodeRequest.ValidUntil),
        DiscountCodeDefinitionProblem.MaxRedemptionsOutOfRange => nameof(CreateDiscountCodeRequest.MaxRedemptions),
        _ => nameof(CreateDiscountCodeRequest.Code),
    };
}
