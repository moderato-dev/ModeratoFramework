using Moderato.Results;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Domain.DiscountCodes;

public interface IDiscountCodeRepository
{
    Task<DiscountCode?> GetAsync(DiscountCodeId discountCodeId, CancellationToken cancellationToken);
    Task<DiscountCode?> FindByCodeAsync(string code, CancellationToken cancellationToken);
    Task<Result<DiscountCodeErrors.NotAvailable>> AddAsync(
        DiscountCode discountCode,
        CancellationToken cancellationToken);
    Task<Result<ConcurrencyConflictError>> SaveAsync(DiscountCode discountCode, CancellationToken cancellationToken);
}
