using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Results;
using Reservations.Application.Contracts.DiscountCodes.Requests;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;

namespace Reservations.Application.DiscountCodes;

public sealed class CreateDiscountCodeHandler(
    IDiscountCodeRepository discountCodes,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<CreateDiscountCodeRequest, Result<CreateDiscountCodeResponse, CreateDiscountCodeError>>
{
    public async Task<Result<CreateDiscountCodeResponse, CreateDiscountCodeError>> HandleAsync(
        CreateDiscountCodeRequest command,
        CancellationToken cancellationToken)
    {
        var created = DiscountCode.Create(
            command.Code,
            command.Percentage,
            command.ValidFrom,
            command.ValidUntil,
            command.MaxRedemptions,
            command.PerformanceId,
            time);
        if (created.IsFailure)
            return created.Failure;

        if (await discountCodes.FindByCodeAsync(created.Value.Code, cancellationToken) is not null)
            return new DiscountCodeErrors.NotAvailable(created.Value.Code);

        using var audit = audits.Begin("audit.discount-codes.created", ("code", created.Value.Code));

        var added = await discountCodes.AddAsync(created.Value, cancellationToken);
        if (added.IsFailure)
            return added.Failure;

        return new CreateDiscountCodeResponse { DiscountCodeId = created.Value.Id, Code = created.Value.Code };
    }
}
