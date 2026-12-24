using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures;
using Moderato.Results;
using Moderato.Testing;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests;

/// <summary>
/// A unique index the module registers (<see cref="SaveErrors{TAggregate,TError}"/>) answers a violation with the
/// module's domain error; every other database error stays an exception.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ViolatingAUniqueIndex(
    CouponsDatabase database
) : IClassFixture<CouponsDatabase>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    private static Coupon NewCoupon(string? code = null, string? label = null) =>
        new(Guid.CreateVersion7(), code ?? Unique("code"), label ?? Unique("label"));

    private async Task<Result<AddCouponError>> AddAsync(Coupon coupon)
    {
        await using var db = database.CreateContext();
        return await new CouponRepository(db).AddAsync(coupon, Cancellation);
    }

    [Fact]
    public async Task Gives_one_of_two_concurrent_adds_the_error_of_the_index()
    {
        var code = Unique("race");

        var results = await Task.WhenAll(AddAsync(NewCoupon(code)), AddAsync(NewCoupon(code)));

        var refused = Assert.Single(results, result => result.IsFailure);
        Assert.Equal(code, refused.AssertFailure().Is<CouponErrors.CodeTaken>().EnteredCode);
    }

    [Fact]
    public async Task Tells_the_indexes_apart_also_when_one_name_starts_with_the_other()
    {
        var stored = NewCoupon();
        (await AddAsync(stored)).AssertSuccess();

        var refused = await AddAsync(NewCoupon(label: stored.Label));

        refused.AssertFailure().Is<CouponErrors.LabelTaken>();
    }

    [Fact]
    public async Task Is_not_misled_by_an_index_name_in_the_duplicate_value()
    {
        var label = $"'{CouponsDbContext.CodeIndex}' {Guid.NewGuid():N}";
        (await AddAsync(NewCoupon(label: label))).AssertSuccess();

        var refused = await AddAsync(NewCoupon(label: label));

        refused.AssertFailure().Is<CouponErrors.LabelTaken>();
    }

    [Fact]
    public async Task Gives_a_change_to_a_taken_value_the_error_and_a_stale_change_the_conflict()
    {
        var (taken, changed) = (NewCoupon(), NewCoupon());
        (await AddAsync(taken)).AssertSuccess();
        (await AddAsync(changed)).AssertSuccess();
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var stale = await second.Coupons.SingleAsync(c => c.Id == changed.Id, Cancellation);
        var coupon = await first.Coupons.SingleAsync(c => c.Id == changed.Id, Cancellation);

        coupon.ChangeCode(taken.Code);
        var refused = await new CouponRepository(first).SaveAsync(coupon, Cancellation);
        var current = await first.Coupons.SingleAsync(c => c.Id == changed.Id, Cancellation);
        current.ChangeCode(Unique("free"));
        (await new CouponRepository(first).SaveAsync(current, Cancellation)).AssertSuccess();
        stale.ChangeCode(Unique("late"));
        var conflict = await new CouponRepository(second).SaveAsync(stale, Cancellation);

        refused.AssertFailure().Is<CouponErrors.CodeTaken>();
        conflict.AssertFailure().Is<ConcurrencyConflictError>();
    }

    [Fact]
    public async Task Leaves_the_callers_transaction_and_a_later_save_usable()
    {
        var stored = NewCoupon();
        (await AddAsync(stored)).AssertSuccess();
        await using var db = database.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Cancellation);
        var repository = new CouponRepository(db);
        var refused = NewCoupon(stored.Code);
        (await repository.AddAsync(refused, Cancellation)).AssertFailure().Is<CouponErrors.CodeTaken>();

        refused.ChangeCode(Unique("retry"));
        (await repository.AddAsync(refused, Cancellation)).AssertSuccess();
        await transaction.CommitAsync(Cancellation);

        await using var reader = database.CreateContext();
        Assert.Equal(1, (await reader.Coupons.SingleAsync(c => c.Id == refused.Id, Cancellation)).Version);
    }

    [Fact]
    public async Task Throws_on_a_violation_of_an_index_that_is_not_registered()
    {
        var stored = NewCoupon();
        (await AddAsync(stored)).AssertSuccess();
        await using var db = database.CreateContext();
        var coupon = NewCoupon(label: stored.Label);

        await Assert.ThrowsAsync<DbUpdateException>(() => new CouponRepository(db).SaveAsync(coupon, Cancellation));
    }

    [Fact]
    public async Task Throws_when_the_model_does_not_have_the_registered_index()
    {
        await using var db = database.CreateContext();
        var errors = new SaveErrors<Coupon, CouponErrors.CodeTaken>()
            .OnUniqueIndex("UX_Coupons_Cod", coupon => new CouponErrors.CodeTaken(coupon.Code));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveAggregateAsync(NewCoupon(), errors, Cancellation));

        Assert.Contains("UX_Coupons_Cod", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Throws_when_a_stored_aggregate_is_saved_without_a_conflict_error()
    {
        await using var db = database.CreateContext();
        var repository = new CouponRepository(db);
        var coupon = NewCoupon();
        (await repository.AddAsync(coupon, Cancellation)).AssertSuccess();

        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.AddAsync(coupon, Cancellation));
    }
}
