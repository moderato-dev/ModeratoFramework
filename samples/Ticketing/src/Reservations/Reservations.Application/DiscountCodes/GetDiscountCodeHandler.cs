using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes;

public sealed record GetDiscountCodeQuery(
    DiscountCodeId DiscountCodeId
) : IQuery<Result<DiscountCodeResponse, DiscountCodeErrors.NotFound>>;

public sealed class GetDiscountCodeHandler(
    IDiscountCodeRepository discountCodes,
    IDiscountCodeRedemptionReadStore redemptions,
    TimeProvider time
) : IQueryHandler<GetDiscountCodeQuery, Result<DiscountCodeResponse, DiscountCodeErrors.NotFound>>
{
    public async Task<Result<DiscountCodeResponse, DiscountCodeErrors.NotFound>> HandleAsync(
        GetDiscountCodeQuery query,
        CancellationToken cancellationToken)
    {
        var code = await discountCodes.GetAsync(query.DiscountCodeId, cancellationToken);
        if (code is null)
            return new DiscountCodeErrors.NotFound(query.DiscountCodeId);

        var redeemedBy = await redemptions.FindAsync(code.Redemptions, cancellationToken);

        return code.ToResponse(time.GetUtcNow(), redeemedBy);
    }
}
