using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes;

public sealed record DeactivateDiscountCodeCommand(DiscountCodeId DiscountCodeId);

public sealed class DeactivateDiscountCodeHandler(
    IDiscountCodeRepository discountCodes,
    IAuditScopeFactory audits
) : ICommandHandler<DeactivateDiscountCodeCommand, Result<DeactivateDiscountCodeError>>
{
    public async Task<Result<DeactivateDiscountCodeError>> HandleAsync(
        DeactivateDiscountCodeCommand command,
        CancellationToken cancellationToken)
    {
        var discountCode = await discountCodes.GetAsync(command.DiscountCodeId, cancellationToken);
        if (discountCode is null)
            return new DiscountCodeErrors.NotFound(command.DiscountCodeId);

        if (!discountCode.IsActive)
            return Result.Ok();

        discountCode.Deactivate();
        using var audit = audits.Begin("audit.discount-codes.deactivated", ("code", discountCode.Code));

        var saved = await discountCodes.SaveAsync(discountCode, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return Result.Ok();
    }
}
