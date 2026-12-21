using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class RepositoriesAndQueryable : IDisposable
{
    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Repositories_returning_lists_and_ports_taking_values_conform()
    {
        var domain = _sample.Add("Banking.Domain", """
            using System.Collections.Generic;
            using System.Threading.Tasks;
            namespace Banking.Domain
            {
                public interface ICustomerAccountsRepository { Task<IReadOnlyList<string>> FindAsync(string name); }
            }
            """);
        var infrastructure = _sample.Add("Banking.Infrastructure.Database", """
            using System.Linq;
            namespace Banking.Infrastructure
            {
                public sealed class CustomerAccountsRepository { private IQueryable<int> Query() => new int[0].AsQueryable(); public int Count() => Query().Count(); }
            }
            """);

        ModuleConventions.For(
            module => module.Domain(domain).Infrastructure(infrastructure)).RepositoriesDoNotExposeIQueryable();
    }

    [Fact]
    public void Repositories_ports_and_contracts_exposing_queryables_are_listed()
    {
        var domain = _sample.Add("Banking.Domain", """
            using System.Linq;
            namespace Banking.Domain
            {
                public interface ICustomerPort { IQueryable<string> All(); void Apply(IQueryable<int> source); }
            }
            """);
        var infrastructure = _sample.Add("Banking.Infrastructure.Database", """
            using System.Linq;
            using System.Threading.Tasks;
            namespace Banking.Infrastructure
            {
                public sealed class AccountRepository
                {
                    public IQueryable<int> Accounts() => new int[0].AsQueryable();
                    public Task<IQueryable<int>> AccountsAsync() => Task.FromResult(new int[0].AsQueryable());
                    public EnumerableQuery<int> Set { get; } = new EnumerableQuery<int>(new int[0]);
                    public int Count() => 0;
                }
            }
            """);
        var contracts = _sample.Add("Banking.Application.Contracts", """
            using System.Linq;
            namespace Banking.Contracts { public sealed class AccountList { public IQueryable<int>? Items { get; set; } } }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(
                module => module.Domain(domain).Infrastructure(
                    infrastructure).ApplicationContracts(contracts)).RepositoriesDoNotExposeIQueryable());

        Assert.Contains("ICustomerPort.All", message, StringComparison.Ordinal);
        Assert.Contains("ICustomerPort.Apply", message, StringComparison.Ordinal);
        Assert.Contains("AccountRepository.Accounts", message, StringComparison.Ordinal);
        Assert.Contains("AccountRepository.AccountsAsync", message, StringComparison.Ordinal);
        Assert.Contains("AccountRepository.Set", message, StringComparison.Ordinal);
        Assert.Contains("AccountList.Items", message, StringComparison.Ordinal);
        Assert.DoesNotContain("AccountRepository.Count", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_without_the_assemblies_it_needs_is_a_configuration_error() =>
        Assert.Throws<InvalidOperationException>(
            () => ModuleConventions.For(_ => { }).RepositoriesDoNotExposeIQueryable());
}
