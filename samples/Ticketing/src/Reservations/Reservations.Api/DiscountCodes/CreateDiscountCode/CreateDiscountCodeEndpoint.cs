using Reservations.Application.Contracts;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.DiscountCodes.CreateDiscountCode;
using Reservations.Domain.Shared.DiscountCodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Reservations.Api.DiscountCodes.CreateDiscountCode;

/// <summary><c>POST /reservations/discount-codes</c> with <c>Idempotency-Key</c>: creates a discount code.</summary>
public sealed class CreateDiscountCodeEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/discount-codes", HandleAsync)
           .WithName("CreateDiscountCode")
           .WithSummary("Creates a discount code: percentage, validity, maximum of redemptions, optionally for one performance.")
           .RequireAuthorization(ReservationsPermissions.DiscountsManage)
           .RequireIdempotencyKey()
           .Audited("audit.discount-codes.created", (CreateDiscountCodeRequest request) => new() { ["code"] = request.Code })
           .Produces<CreateDiscountCodeResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);

    private static async Task<IResult> HandleAsync(
        CreateDiscountCodeRequest request, CreateDiscountCodeHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).Match(
            ok => TypedResults.Created($"/reservations/discount-codes/{ok.DiscountCodeId}", ok),
            error => error switch
            {
                InvalidDiscountCodeError e => problems.Validation(e, FieldOf(e.Problem)),
                DiscountCodeTakenError e => problems.Create(e, StatusCodes.Status409Conflict),
            });

    private static string FieldOf(DiscountCodeDefinitionProblem problem) => problem switch
    {
        DiscountCodeDefinitionProblem.PercentageOutOfRange => nameof(CreateDiscountCodeRequest.Percentage),
        DiscountCodeDefinitionProblem.ValidityInvalid => nameof(CreateDiscountCodeRequest.ValidUntil),
        DiscountCodeDefinitionProblem.MaxRedemptionsOutOfRange => nameof(CreateDiscountCodeRequest.MaxRedemptions),
        _ => nameof(CreateDiscountCodeRequest.Code),
    };
}
