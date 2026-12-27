using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class AggregatesAndAuditConfiguration : IDisposable
{
    private readonly Sample _sample = new();
    private readonly System.Reflection.Assembly _domain;

    public AggregatesAndAuditConfiguration() =>
        _domain = _sample.Add("Banking.Domain", """
            namespace Banking.Domain
            {
                public sealed class CustomerAccounts : Moderato.Domain.AggregateRoot { }
                public sealed class Loan : Moderato.Domain.AggregateRoot { }
                public abstract class SharedBase : Moderato.Domain.AggregateRoot { }
                public sealed class Money { }
            }
            """);

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Aggregates_with_an_audit_configuration_conform() =>
        ModuleConventions.For(module => module.Domain(_domain)).EveryAggregateHasAuditConfiguration(
            [_domain.GetType("Banking.Domain.CustomerAccounts")!, _domain.GetType("Banking.Domain.Loan")!]);

    [Fact]
    public void Every_aggregate_without_one_is_listed_and_other_types_are_not_aggregates()
    {
        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.Domain(_domain)).EveryAggregateHasAuditConfiguration(
                [_domain.GetType("Banking.Domain.CustomerAccounts")!]));

        Assert.Contains("Banking.Domain.Loan", message, StringComparison.Ordinal);
        Assert.DoesNotContain("CustomerAccounts", message, StringComparison.Ordinal);
        Assert.DoesNotContain("SharedBase", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Money", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_unit_type_in_the_shared_domain_assembly_is_an_aggregate_too()
    {
        using var sample = new Sample();
        sample.Add("Moderato.Units.Primitives", """
            namespace Moderato.Units.Primitives
            {
                public abstract class Unit { }
                public abstract class Unit<TParent> : Unit where TParent : Unit { }
            }
            """);
        var shared = sample.Add("Shops.Domain.Shared", """
            namespace Shops.Domain.Shared
            {
                public sealed class Region : Moderato.Units.Primitives.Unit { }
                public sealed class Shop : Moderato.Units.Primitives.Unit<Region> { }
                public sealed class ShopNames { }
            }
            """);
        var domain = sample.Add("Shops.Domain", "namespace Shops.Domain { public sealed class Price { } }");

        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.Domain(domain)).EveryAggregateHasAuditConfiguration(
                [shared.GetType("Shops.Domain.Shared.Region")!]));

        Assert.Contains("Shops.Domain.Shared.Shop has no audit configuration", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Region", message, StringComparison.Ordinal);
        Assert.DoesNotContain("ShopNames", message, StringComparison.Ordinal);
    }
}
