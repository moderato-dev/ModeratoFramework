using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class ModulesReferencingOtherModules : IDisposable
{
    private readonly Sample _sample = new();

    public ModulesReferencingOtherModules()
    {
        _sample.Add(
            "Customers.Domain.Shared",
            "namespace Customers { public readonly record struct CustomerId(long Value); }");
        _sample.Add(
            "Customers.Application.Contracts",
            "namespace Customers { public sealed record CustomerDto(CustomerId Id); }");
        _sample.Add("Customers.Domain", "namespace Customers.Domain { public sealed class Customer { } }");
        _sample.Add(
            "Customers.Infrastructure.Database",
            "namespace Customers.Infrastructure { public sealed class CustomerRepository { } }");
    }

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Another_modules_application_contracts_may_be_used()
    {
        var application = _sample.Add(
            "Banking.Application",
            "namespace Banking { public sealed class Uses { public Customers.CustomerDto? Dto { get; set; } public "
            + "Customers.CustomerId Id { get; set; } } }");

        ModuleConventions.For(module => module.Application(application)).ModulesReferenceOnlyContracts();
    }

    [Fact]
    public void Another_modules_domain_and_infrastructure_may_not_be_used_and_every_offender_is_listed()
    {
        var application = _sample.Add(
            "Banking.Application",
            "namespace Banking { public sealed class Uses { public Customers.Domain.Customer? A { get; set; } public "
            + "Customers.Infrastructure.CustomerRepository? B { get; set; } public Customers.CustomerDto? C { get; "
                + "set; } } }");

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Application(application)).ModulesReferenceOnlyContracts());

        Assert.Contains("Banking.Application", message, StringComparison.Ordinal);
        Assert.Contains("Customers.Domain", message, StringComparison.Ordinal);
        Assert.Contains("Customers.Infrastructure.Database", message, StringComparison.Ordinal);
        Assert.DoesNotContain("references Customers.Application.Contracts", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Another_modules_domain_shared_is_allowed_next_to_its_contracts()
    {
        var application = _sample.Add(
            "Banking.Application",
            "namespace Banking { public sealed class Uses { public Customers.CustomerDto? Dto { get; set; } public "
            + "Customers.CustomerId Id { get; set; } } }");

        ModuleConventions.For(module => module.Application(application)).ModulesReferenceOnlyContracts();
    }

    [Fact]
    public void Another_modules_domain_shared_is_not_allowed_without_its_contracts()
    {
        var domain = _sample.Add(
            "Banking.Domain",
            "namespace Banking { public sealed class Uses { public Customers.CustomerId Id { get; set; } } }");

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Domain(domain)).ModulesReferenceOnlyContracts());

        Assert.Contains("Customers.Domain.Shared", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Of_a_framework_module_only_the_contracts_and_of_the_audit_module_nothing_may_be_used()
    {
        _sample.Add("Moderato.Modules.Identity", "namespace Identity { public sealed class Accounts { } }");
        _sample.Add("Moderato.Modules.Identity.Contracts", "namespace Identity { public sealed class Account { } }");
        _sample.Add("Moderato.Modules.Audit.Contracts", "namespace Audit { public sealed class AuditItem { } }");
        var application = _sample.Add(
            "Banking.Application",
            "namespace Banking { public sealed class Uses { public Identity.Accounts? A { get; set; } public "
            + "Identity.Account? B { get; set; } public Audit.AuditItem? C { get; set; } } }");

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Application(application)).ModulesReferenceOnlyContracts());

        Assert.Contains("Moderato.Modules.Audit.Contracts", message, StringComparison.Ordinal);
        Assert.Contains("Moderato.Modules.Identity", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Moderato.Modules.Identity.Contracts", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_module_may_use_its_own_layers()
    {
        var domain = _sample.Add("Banking.Domain", "namespace Banking.Domain { public sealed class Account { } }");
        var application = _sample.Add(
            "Banking.Application",
            "namespace Banking { public sealed class Uses { public Banking.Domain.Account? A { get; set; } } }");

        ModuleConventions.For(module => module.Domain(domain).Application(application)).ModulesReferenceOnlyContracts();
    }

    [Fact]
    public void Every_layer_of_the_module_is_checked()
    {
        var domain = _sample.Add(
            "Banking.Domain",
            "namespace Banking.Domain { public sealed class Uses { public Customers.Domain.Customer? A { get; set; } } "
            + "}");
        var api = _sample.Add(
            "Banking.Api",
            "namespace Banking.Api { public sealed class Uses { public Customers.Infrastructure.CustomerRepository? A "
            + "{ get; set; } } }");

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Domain(domain).Api(api)).ModulesReferenceOnlyContracts());

        Assert.Contains("Banking.Domain", message, StringComparison.Ordinal);
        Assert.Contains("Banking.Api", message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_assembly_that_is_not_a_module_project_is_a_configuration_error()
    {
        var other = _sample.Add("Banking.Tools", "namespace Banking { public sealed class Tool { } }");

        Assert.Throws<InvalidOperationException>(
            () => ModuleConventions.For(module => module.Application(other)).ModulesReferenceOnlyContracts());
    }

    [Fact]
    public void A_rule_without_the_assemblies_it_needs_is_a_configuration_error() =>
        Assert.Throws<InvalidOperationException>(() => ModuleConventions.For(_ => { }).ModulesReferenceOnlyContracts());
}
