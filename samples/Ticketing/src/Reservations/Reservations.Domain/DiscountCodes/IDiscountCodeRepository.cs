using Reservations.Domain.Shared.DiscountCodes;
using Moderato.Results;

namespace Reservations.Domain.DiscountCodes;

/// <summary>Discount codes in and out, whole.</summary>
public interface IDiscountCodeRepository
{
    /// <summary>The discount code, or <see langword="null"/>.</summary>
    /// <param name="discountCodeId">The ID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The code or <see langword="null"/>.</returns>
    Task<DiscountCode?> GetAsync(DiscountCodeId discountCodeId, CancellationToken cancellationToken);

    /// <summary>The tenant's discount code with this code (upper-cased), or <see langword="null"/>.</summary>
    /// <param name="code">The code.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The code or <see langword="null"/>.</returns>
    Task<DiscountCode?> FindByCodeAsync(string code, CancellationToken cancellationToken);

    /// <summary>Stores a new or changed discount code, guarded by its version.</summary>
    /// <param name="discountCode">The code.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>Success, or a conflict.</returns>
    Task<Result<ConcurrencyConflictError>> SaveAsync(DiscountCode discountCode, CancellationToken cancellationToken);
}
