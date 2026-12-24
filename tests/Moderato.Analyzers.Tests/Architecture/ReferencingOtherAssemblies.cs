using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Moderato.Analyzers.Architecture;
using Moderato.Analyzers.Tests.Infrastructure;

namespace Moderato.Analyzers.Tests.Architecture;

public sealed class ReferencingOtherAssemblies
{
    private const string Code = "public sealed class Marker;";

    [Fact]
    public Task A_domain_project_on_the_shared_framework_and_BCL_only_Moderato_packages_is_not_reported() =>
        VerifyAsync(
            "Banking.Domain",
            [
                "Banking.Domain.Shared",
                "Moderato.StronglyTypedValues",
                "Moderato.Domain",
                "Moderato.Layer.Domain",
                "Microsoft.Bcl.TimeProvider"
            ]);

    [Fact]
    public Task Domain_Shared_on_its_layer_package_and_any_family_primitives_is_not_reported() =>
        VerifyAsync(
            "Banking.Domain.Shared",
            ["Moderato.Layer.Domain.Shared", "Moderato.MultiTenancy.Primitives", "Moderato.Billing.Primitives"]);

    [Fact]
    public Task A_domain_project_seeing_a_family_abstractions_package_is_reported() =>
        VerifyAsync(
            "Banking.Domain",
            ["Moderato.MultiTenancy.Abstractions", "Acme.Primitives"],
            Expected(DiagnosticIds.DomainReference, "Banking.Domain", "Moderato.MultiTenancy.Abstractions"),
            Expected(DiagnosticIds.DomainReference, "Banking.Domain", "Acme.Primitives"));

    [Fact]
    public Task A_domain_project_referencing_EF_Core_ASP_NET_Core_or_other_packages_is_reported() =>
        VerifyAsync(
            "Banking.Domain",
            [
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore.Http.Abstractions",
                "Azure.Messaging.ServiceBus",
                "Moderato.Messaging"
            ],
            Expected(DiagnosticIds.DomainReference, "Banking.Domain", "Microsoft.EntityFrameworkCore"),
            Expected(DiagnosticIds.DomainReference, "Banking.Domain", "Microsoft.AspNetCore.Http.Abstractions"),
            Expected(DiagnosticIds.DomainReference, "Banking.Domain", "Azure.Messaging.ServiceBus"),
            Expected(DiagnosticIds.DomainReference, "Banking.Domain", "Moderato.Messaging"));

    [Fact]
    public Task A_domain_project_may_see_an_approved_package_listed_in_the_globalconfig() =>
        VerifyAsync(
            "Banking.Domain.Shared",
            ["NodaTime", "Acme.Money", "Acme.Money.Json", "Other.Package"],
            globalConfig: "moderato.domain_allowed_references = NodaTime, Acme.Money*",
            Expected(DiagnosticIds.DomainReference, "Banking.Domain.Shared", "Other.Package"));

    [Fact]
    public Task Domain_Shared_seeing_Moderato_Domain_is_reported() =>
        VerifyAsync(
            "Banking.Domain.Shared",
            ["Moderato.StronglyTypedValues", "Moderato.Domain"],
            Expected(DiagnosticIds.DomainSharedSeesDomain, "Banking.Domain.Shared"));

    [Fact]
    public Task A_layer_referencing_an_outer_layer_of_its_own_module_is_reported() =>
        VerifyAsync(
            "Banking.Domain",
            ["Banking.Domain.Shared", "Banking.Infrastructure.Database", "Banking.Application"],
            Expected(
                DiagnosticIds.LayerReference,
                "Banking.Domain",
                "Domain",
                "Banking.Infrastructure.Database",
                "Infrastructure"),
            Expected(DiagnosticIds.LayerReference, "Banking.Domain", "Domain", "Banking.Application", "Application"));

    [Fact]
    public Task Contracts_referencing_the_domain_and_endpoints_referencing_infrastructure_are_reported() =>
        Task.WhenAll(
            VerifyAsync(
                "Banking.Application.Contracts",
                ["Banking.Domain.Shared", "Banking.Domain"],
                Expected(
                    DiagnosticIds.LayerReference,
                    "Banking.Application.Contracts",
                    "Application.Contracts",
                    "Banking.Domain",
                    "Domain")),
            VerifyAsync(
                "Banking.Api",
                ["Banking.Application", "Banking.Domain", "Banking.Infrastructure.Database"],
                Expected(
                    DiagnosticIds.LayerReference,
                    "Banking.Api",
                    "Api",
                    "Banking.Infrastructure.Database",
                    "Infrastructure")));

    [Fact]
    public Task Inward_references_within_a_module_are_not_reported() =>
        Task.WhenAll(
            VerifyAsync(
                "Banking.Application",
                ["Banking.Application.Contracts", "Banking.Domain", "Banking.Domain.Shared"]),
            VerifyAsync(
                "Banking.Infrastructure.Database",
                ["Banking.Application", "Banking.Domain", "Banking.Infrastructure.Payments"]),
            VerifyAsync("Banking.Module", ["Banking.Api", "Banking.Infrastructure.Database", "Banking.Application"]));

    [Fact]
    public Task Another_modules_contracts_and_their_Domain_Shared_are_not_reported()
    {
        return VerifyAsync("Banking.Application", CustomersContractsAsync, globalConfig: null);

        static async Task<MetadataReference[]> CustomersContractsAsync()
        {
            var shared = await Assemblies.CompileAsync(
                "Customers.Domain.Shared",
                "public readonly record struct CustomerId(long Value);");
            var contracts = await Assemblies.CompileAsync(
                "Customers.Application.Contracts", "public sealed record CustomerResponse(CustomerId Id);", shared);
            return [shared, contracts];
        }
    }

    [Fact]
    public Task Another_modules_Domain_Shared_without_its_contracts_or_any_other_project_is_reported() =>
        VerifyAsync(
            "Banking.Application",
            ["Customers.Domain.Shared", "Customers.Domain", "Moderato.Modules.Audit.Application"],
            Expected(DiagnosticIds.ModuleReference, "Banking.Application", "Customers.Domain.Shared", "Customers"),
            Expected(DiagnosticIds.ModuleReference, "Banking.Application", "Customers.Domain", "Customers"),
            Expected(
                DiagnosticIds.ModuleReference,
                "Banking.Application",
                "Moderato.Modules.Audit.Application",
                "Moderato.Modules.Audit"));

    [Fact]
    public Task A_framework_module_is_reported_except_its_contracts_and_of_the_audit_module_also_those() =>
        VerifyAsync(
            "Banking.Application",
            [
                "Moderato.Modules.Identity",
                "Moderato.Modules.Identity.Contracts",
                "Moderato.Modules.Audit",
                "Moderato.Modules.Audit.Contracts",
                "Moderato.Auditing.Primitives",
            ],
            Expected(
                DiagnosticIds.ModuleReference,
                "Banking.Application",
                "Moderato.Modules.Identity",
                "Moderato.Modules.Identity"),
            Expected(
                DiagnosticIds.ModuleReference,
                "Banking.Application",
                "Moderato.Modules.Audit",
                "Moderato.Modules.Audit"),
            Expected(
                DiagnosticIds.ModuleReference,
                "Banking.Application",
                "Moderato.Modules.Audit.Contracts",
                "Moderato.Modules.Audit"));

    [Fact]
    public Task Projects_that_are_not_module_projects_are_not_checked() =>
        Task.WhenAll(
            VerifyAsync("Banking.Domain.Tests", ["Banking.Infrastructure.Database", "Microsoft.EntityFrameworkCore"]),
            VerifyAsync(
                "Banking.Host",
                ["Banking.Module", "Customers.Module", "Microsoft.AspNetCore.Http.Abstractions"]),
            VerifyAsync("Moderato.Domain", ["Moderato.Messaging"]),
            VerifyAsync("Banking.Infrastructure.Database.Tests", ["Banking.Module"]));

    [Fact]
    public Task Vendor_packages_named_like_a_layer_are_not_other_modules() =>
        VerifyAsync(
            "Banking.Infrastructure.Sanctions",
            [
                "Microsoft.Extensions.AmbientMetadata.Application",
                "OpenTelemetry.Api",
                "System.Example.Domain",
                "Azure.Example.Module"
            ]);

    [Fact]
    public Task A_domain_project_referencing_a_vendor_package_named_like_a_layer_is_reported_as_a_domain_reference() =>
        VerifyAsync(
            "Banking.Domain",
            ["Microsoft.Extensions.AmbientMetadata.Application"],
            Expected(
                DiagnosticIds.DomainReference,
                "Banking.Domain",
                "Microsoft.Extensions.AmbientMetadata.Application"));

    private static DiagnosticResult Expected(string id, params object[] arguments) =>
        TestSetup.Diagnostic(id).WithArguments(arguments);

    private static Task VerifyAsync(string assemblyName, string[] references, params DiagnosticResult[] expected) =>
        VerifyAsync(assemblyName, references, globalConfig: null, expected);

    private static Task VerifyAsync(
        string assemblyName,
        string[] references,
        string? globalConfig,
        params DiagnosticResult[] expected) =>
        VerifyAsync(assemblyName, () => CompileAllAsync(references), globalConfig, expected);

    private static async Task VerifyAsync(
        string assemblyName,
        Func<Task<MetadataReference[]>> compile,
        string? globalConfig,
        params DiagnosticResult[] expected)
    {
        var spec = await AnalyzerSpec<LayerReferenceAnalyzer>.CreateAsync(Code, assemblyName);
        spec.TestState.AdditionalReferences.AddRange(await compile());
        if (globalConfig is not null)
            spec.TestState.AnalyzerConfigFiles.Add(("/.globalconfig", "is_global = true\n" + globalConfig));
        spec.ExpectedDiagnostics.AddRange(expected);
        await spec.RunAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<MetadataReference[]> CompileAllAsync(string[] names) =>
        await Task.WhenAll(names.Select(name => Assemblies.CompileAsync(name)));
}
