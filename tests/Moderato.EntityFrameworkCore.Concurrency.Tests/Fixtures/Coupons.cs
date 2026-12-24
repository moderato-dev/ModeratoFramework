using Microsoft.EntityFrameworkCore;
using Moderato.Domain;
using Moderato.Results;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures;

/// <summary>An aggregate EF Core maps directly, unique by its code and by its label.</summary>
public sealed class Coupon(
    Guid id,
    string code,
    string label
) : AggregateRoot
{
    public Guid Id { get; private set; } = id;

    public string Code { get; private set; } = code;

    public string Label { get; private set; } = label;

    public void ChangeCode(string code) => Code = code;
}

public static class CouponErrors
{
    public sealed record CodeTaken(string EnteredCode) : StateConflictError("coupons.code-taken");

    public sealed record LabelTaken(string Label) : StateConflictError("coupons.label-taken");
}

public union AddCouponError(CouponErrors.CodeTaken, CouponErrors.LabelTaken);

public union SaveCouponError(CouponErrors.CodeTaken, ConcurrencyConflictError);

public sealed class CouponsDbContext(
    DbContextOptions<CouponsDbContext> options
) : DbContext(options)
{
    public const string CodeIndex = "UX_Coupons_Code";
    public const string LabelIndex = "UX_Coupons_Code_Label";

    public DbSet<Coupon> Coupons => Set<Coupon>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Coupon>(coupon =>
    {
        coupon.Property(c => c.Id).ValueGeneratedNever();
        coupon.Property(c => c.Code).HasMaxLength(100);
        coupon.Property(c => c.Label).HasMaxLength(100);
        coupon.HasIndex(c => c.Code).IsUnique().HasDatabaseName(CodeIndex);
        coupon.HasIndex(c => c.Label).IsUnique().HasDatabaseName(LabelIndex);
        coupon.HasVersion();
    });
}

public sealed class CouponRepository(
    CouponsDbContext db
)
{
    private static readonly SaveErrors<Coupon, AddCouponError> AddErrors = new SaveErrors<Coupon, AddCouponError>()
        .OnUniqueIndex(CouponsDbContext.CodeIndex, coupon => new CouponErrors.CodeTaken(coupon.Code))
        .OnUniqueIndex(CouponsDbContext.LabelIndex, coupon => new CouponErrors.LabelTaken(coupon.Label));

    private static readonly SaveErrors<Coupon, SaveCouponError> SaveErrors =
        new SaveErrors<Coupon, SaveCouponError>(conflict => conflict)
            .OnUniqueIndex(CouponsDbContext.CodeIndex, coupon => new CouponErrors.CodeTaken(coupon.Code));

    public Task<Result<AddCouponError>> AddAsync(Coupon coupon, CancellationToken cancellationToken) =>
        db.SaveAggregateAsync(coupon, AddErrors, cancellationToken);

    public Task<Result<SaveCouponError>> SaveAsync(Coupon coupon, CancellationToken cancellationToken) =>
        db.SaveAggregateAsync(coupon, SaveErrors, cancellationToken);
}

/// <summary>A database with the coupons schema, created from the model.</summary>
public sealed class CouponsDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public CouponsDbContext CreateContext() => Create(Database.ConnectionString);

    private static CouponsDbContext Create(string connectionString) =>
        new(new DbContextOptionsBuilder<CouponsDbContext>().UseSqlServer(connectionString).Options);

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var db = Create(connectionString);
        await db.Database.EnsureCreatedAsync(cancellationToken);
    }
}
