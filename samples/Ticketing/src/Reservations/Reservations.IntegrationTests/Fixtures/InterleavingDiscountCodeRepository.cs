using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;
using Moderato.Testing;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.DiscountCodes.Errors;
using Reservations.Infrastructure.Database.DiscountCodes;

namespace Reservations.IntegrationTests.Fixtures;

public sealed class InterleavingDiscountCodeRepository(
    DiscountCodeRepository inner,
    ConcurrentCodes codes,
    IServiceScopeFactory scopes,
    ITenantContext tenant,
    TimeProvider time
) : IDiscountCodeRepository
{
    public Task<DiscountCode?> GetAsync(DiscountCodeId discountCodeId, CancellationToken cancellationToken) =>
        inner.GetAsync(discountCodeId, cancellationToken);

    public Task<DiscountCode?> FindByCodeAsync(string code, CancellationToken cancellationToken) =>
        inner.FindByCodeAsync(code, cancellationToken);

    public async Task<Result<DiscountCodeErrors.NotAvailable>> AddAsync(
        DiscountCode discountCode,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(discountCode);
        if (codes.Take(discountCode.Code))
            await AddForAnotherUserAsync(discountCode.Code, cancellationToken);
        return await inner.AddAsync(discountCode, cancellationToken);
    }

    public Task<Result<ConcurrencyConflictError>> SaveAsync(
        DiscountCode discountCode,
        CancellationToken cancellationToken) =>
        inner.SaveAsync(discountCode, cancellationToken);

    private async Task AddForAnotherUserAsync(string code, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(
            tenant.TenantId ?? throw new InvalidOperationException("No tenant."));
        var now = time.GetUtcNow();
        var other = DiscountCode.Create(code, 10, now, now.AddDays(1), 1, null, time).AssertSuccess();
        var repository = scope.ServiceProvider.GetRequiredService<DiscountCodeRepository>();
        (await repository.AddAsync(other, cancellationToken)).AssertSuccess();
    }
}
