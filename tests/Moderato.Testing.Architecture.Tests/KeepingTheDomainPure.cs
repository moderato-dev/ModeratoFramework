using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class KeepingTheDomainPure : IDisposable
{
    private readonly Sample _sample = new();

    public KeepingTheDomainPure()
    {
        _sample.Add(
            "Microsoft.EntityFrameworkCore",
            "namespace Microsoft.EntityFrameworkCore { public class DbContext { } }");
        _sample.Add(
            "Microsoft.AspNetCore.Http",
            "namespace Microsoft.AspNetCore.Http { public interface IResult { } }");
        _sample.Add(
            "Acme.Vogen",
            "namespace Acme.Vogen { public sealed class ValueObjectAttribute : System.Attribute { } }");
    }

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void A_domain_using_only_the_bcl_and_moderato_packages_is_pure()
    {
        var domain = _sample.Add("Banking.Domain", """
            using System.Collections.Generic;
            using System.Linq;
            using Moderato.Results;
            namespace Banking.Domain { public sealed class Account : Moderato.Domain.AggregateRoot { public IReadOnlyList<int> Numbers => new List<int>().ToList(); public Result<int, ConcurrencyConflictError> Next() => 1; } }
            """);

        ModuleConventions.For(module => module.Domain(domain)).DomainIsPure();
    }

    [Fact]
    public void A_domain_shared_using_a_family_primitives_package_is_pure()
    {
        _sample.Add(
            "Moderato.Billing.Primitives",
            "namespace Moderato.Billing.Primitives { public readonly record struct InvoiceNumber(string Value); }");
        var shared = _sample.Add(
            "Banking.Domain.Shared",
            "namespace Banking { public sealed class Invoice { public Moderato.Billing.Primitives.InvoiceNumber Number "
            + "{ get; set; } } }");

        ModuleConventions.For(module => module.DomainShared(shared)).DomainIsPure();
    }

    [Fact]
    public void A_domain_using_entity_framework_and_aspnet_core_is_not_pure_and_both_are_listed()
    {
        var domain = _sample.Add("Banking.Domain", """
            namespace Banking.Domain { public sealed class Account { public Microsoft.EntityFrameworkCore.DbContext? Db { get; set; } public Microsoft.AspNetCore.Http.IResult? Result { get; set; } public System.Collections.Generic.List<int>? Ok { get; set; } } }
            """);

        var message = Violations.Of(() => ModuleConventions.For(module => module.Domain(domain)).DomainIsPure());

        Assert.Contains("Banking.Domain", message, StringComparison.Ordinal);
        Assert.Contains("Microsoft.EntityFrameworkCore", message, StringComparison.Ordinal);
        Assert.Contains("Microsoft.AspNetCore.Http", message, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Collections", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Domain_shared_is_held_to_the_same_rule()
    {
        var shared = _sample.Add(
            "Banking.Domain.Shared",
            "namespace Banking { public sealed class Constants { public Microsoft.EntityFrameworkCore.DbContext? Db { "
            + "get; set; } } }");

        var message = Violations.Of(() => ModuleConventions.For(module => module.DomainShared(shared)).DomainIsPure());

        Assert.Contains("Banking.Domain.Shared", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_project_can_allow_a_named_package()
    {
        var domain = _sample.Add(
            "Banking.Domain",
            "namespace Banking.Domain { [Acme.Vogen.ValueObject] public sealed class Account { } }");

        ModuleConventions.For(module => module.Domain(domain).AllowDomainReferences("Acme.Vogen")).DomainIsPure();
    }

    [Fact]
    public void A_project_can_allow_a_package_prefix()
    {
        var domain = _sample.Add(
            "Banking.Domain",
            "namespace Banking.Domain { [Acme.Vogen.ValueObject] public sealed class Account { } }");

        ModuleConventions.For(module => module.Domain(domain).AllowDomainReferences("Acme.*")).DomainIsPure();
    }

    [Fact]
    public void Domain_shared_may_not_see_moderato_domain()
    {
        var shared = _sample.Add(
            "Banking.Domain.Shared",
            "namespace Banking { public sealed class Root : Moderato.Domain.AggregateRoot { } }");

        var message = Violations.Of(() => ModuleConventions.For(module => module.DomainShared(shared)).DomainIsPure());

        Assert.Contains("Moderato.Domain", message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_domain_may_use_its_own_domain_shared()
    {
        var shared = _sample.Add(
            "Banking.Domain.Shared",
            "namespace Banking { public readonly record struct AccountId(long Value); }");
        var domain = _sample.Add(
            "Banking.Domain",
            "namespace Banking.Domain { public sealed class A { public Banking.AccountId Id { get; set; } } }");

        ModuleConventions.For(module => module.Domain(domain).DomainShared(shared)).DomainIsPure();
    }

    [Fact]
    public void The_domain_may_not_use_a_higher_layer_of_its_module()
    {
        var application = _sample.Add(
            "Banking.Application",
            "namespace Banking.Application { public sealed class Handler { } }");
        var domain = _sample.Add(
            "Banking.Domain",
            "namespace Banking.Domain { public sealed class B { public Banking.Application.Handler? H { get; set; } } "
            + "}");

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Domain(domain).Application(application)).DomainIsPure());

        Assert.Contains("Banking.Application", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_without_the_assemblies_it_needs_is_a_configuration_error() =>
        Assert.Throws<InvalidOperationException>(() => ModuleConventions.For(_ => { }).DomainIsPure());
}
