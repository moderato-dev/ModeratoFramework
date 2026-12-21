using System.Globalization;
using Moderato.StronglyTypedValues.Tests.Fixtures;

namespace Moderato.StronglyTypedValues.Tests;

/// <summary>
/// Minimal APIs bind a route or query value to any <see cref="IParsable{TSelf}"/> via
/// <c>TryParse(string, IFormatProvider, out T)</c> with the invariant culture: <c>/accounts/{accountId}</c> binds
/// <c>AccountId</c>.
/// </summary>
public sealed class BindingARouteValue
{
    [Fact]
    public void Binds_a_long_id()
    {
        Assert.True(Bind<CustomerId>("42", out var customer));
        Assert.Equal(new CustomerId(42), customer);
    }

    [Fact]
    public void Binds_a_guid_id()
    {
        Assert.True(Bind<AccountId>("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47", out var account));
        Assert.Equal(new AccountId(new Guid("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47")), account);
    }

    [Fact]
    public void Rejects_a_malformed_value_so_the_endpoint_returns_400() => Assert.False(Bind<BranchId>("seven", out _));

    [Fact]
    public void Works_through_the_IId_constraint_alone()
    {
        Assert.True(BindId<CustomerId, long>("42", out var customer));
        Assert.Equal(42, customer.Value);
    }

    private static bool Bind<T>(string? value, out T result)
        where T : IParsable<T> =>
        T.TryParse(value, CultureInfo.InvariantCulture, out result!);

    private static bool BindId<TId, TValue>(string? value, out TId result)
        where TId : struct, IId<TId, TValue>
        where TValue : notnull =>
        TId.TryParse(value, CultureInfo.InvariantCulture, out result);
}
