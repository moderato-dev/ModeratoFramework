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
}
