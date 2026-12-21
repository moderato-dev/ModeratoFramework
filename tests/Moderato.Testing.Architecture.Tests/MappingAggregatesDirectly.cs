using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class MappingAggregatesDirectly : IDisposable
{
    private readonly Sample _sample = new();
    private readonly System.Reflection.Assembly _domain;

    public MappingAggregatesDirectly() =>
        _domain = _sample.Add("Banking.Domain", """
            namespace Banking.Domain
            {
                public sealed class Account : Moderato.Domain.AggregateRoot { }
                public sealed class Customer : Moderato.Domain.AggregateRoot { }
                public sealed class Loan : Moderato.Domain.AggregateRoot { }
                public sealed record SeatRow(string Name);
            }
            """);

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void A_database_project_mapping_the_aggregates_themselves_conforms()
    {
        var infrastructure = _sample.Add("Banking.Infrastructure.Database", """
            namespace Banking.Infrastructure
            {
                public sealed class AccountRepository { public Banking.Domain.Account? Find() => null; }
                public sealed class SeatRowConfiguration { }
            }
            """);

        ModuleConventions.For(
            module => module.Domain(_domain).Infrastructure(infrastructure)).AggregatesAreMappedDirectly();
    }

    [Fact]
    public void Row_classes_and_ToDomain_copies_of_an_aggregate_are_listed()
    {
        var infrastructure = _sample.Add("Banking.Infrastructure.Database", """
            namespace Banking.Infrastructure
            {
                internal sealed class AccountRow { public long Id { get; set; } }
                internal sealed class CustomerRecord { public Banking.Domain.Customer ToDomain() => new(); }
                public sealed class AccountRepository { public Banking.Domain.Account? Find() => null; }
            }
            """);

        var message = Violations.Of(() =>
            ModuleConventions.For(
                module => module.Domain(_domain).Infrastructure(infrastructure)).AggregatesAreMappedDirectly());

        Assert.Contains("Banking.Infrastructure.AccountRow", message, StringComparison.Ordinal);
        Assert.Contains("Banking.Infrastructure.CustomerRecord", message, StringComparison.Ordinal);
        Assert.DoesNotContain("AccountRepository", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_separate_persistence_model_named_on_purpose_conforms()
    {
        var infrastructure = _sample.Add("Banking.Infrastructure.Database", """
            namespace Banking.Infrastructure
            {
                public sealed class LoanRow { public Banking.Domain.Loan ToDomain() => new(); }
            }
            """);

        ModuleConventions.For(module => module.Domain(_domain).Infrastructure(infrastructure))
            .AggregatesAreMappedDirectly(infrastructure.GetType("Banking.Infrastructure.LoanRow")!);
    }
}
