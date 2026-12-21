namespace Moderato.StronglyTypedValues.Generators.Tests;

public sealed class GeneratingTheCatalog
{
    [Fact]
    public void Assembly_with_ids_gets_one_catalog_that_visits_every_id_in_name_order()
    {
        var run = GeneratorHarness.Run(
        [
            """
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """,
            """
            namespace Banking.Accounts;

            [Moderato.StronglyTypedValues.StronglyTypedId(Moderato.StronglyTypedValues.GuidKind.V7)]
            public readonly partial record struct AccountId(System.Guid Value);
            """,
        ]);

        Assert.Empty(run.CompilationProblems);
        var catalog = run.Source("Banking.Domain.Shared.BankingStronglyTypedValues.g.cs");
        var account = catalog.IndexOf(
            "visitor.VisitId<global::Banking.Accounts.AccountId, global::System.Guid>(null);",
            StringComparison.Ordinal);
        var customer = catalog.IndexOf(
            "visitor.VisitId<global::Banking.Customers.CustomerId, long>(null);",
            StringComparison.Ordinal);
        Assert.InRange(account, 0, customer - 1);
    }

    [Fact]
    public void Catalog_is_exposed_as_a_static_IStronglyTypedValueCatalog()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """);

        var catalog = run.Compilation.GetTypeByMetadataName("Banking.Domain.Shared.BankingStronglyTypedValues")!;
        var property = catalog.GetMembers("Catalog").OfType<Microsoft.CodeAnalysis.IPropertySymbol>().Single();

        Assert.True(property.IsStatic);
        Assert.Equal("Moderato.StronglyTypedValues.IStronglyTypedValueCatalog", property.Type.ToDisplayString());
        Assert.Contains(
            "Moderato.StronglyTypedValues.IStronglyTypedValueCatalog",
            catalog.AllInterfaces.Select(type => type.ToDisplayString()));
    }

    [Fact]
    public void Assembly_without_ids_gets_no_source_at_all()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Accounts;

            public readonly record struct Money(decimal Value);
            """);

        Assert.Empty(run.HintNames);
        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Fact]
    public void Assembly_that_only_uses_ids_of_a_referenced_assembly_gets_no_source_at_all()
    {
        var domainShared = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """);
        var application = GeneratorHarness.CreateCompilation(
            ["""
            namespace Banking.Application;

            public sealed record GetCustomer(Banking.Customers.CustomerId Id);
            """],
            "Banking.Application")
            .AddReferences(domainShared.Compilation.ToMetadataReference());

        var driver = GeneratorHarness.CreateDriver().RunGenerators(application, TestContext.Current.CancellationToken);

        Assert.Empty(driver.GetRunResult().GeneratedTrees);
        Assert.Empty(driver.GetRunResult().Diagnostics);
    }

    [Fact]
    public void Assembly_with_only_invalid_ids_gets_no_catalog()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Accounts;

            [Moderato.StronglyTypedValues.StronglyTypedId(Moderato.StronglyTypedValues.GuidKind.V7)]
            public readonly record struct AccountId(System.Guid Value);
            """);

        Assert.Empty(run.HintNames);
        Assert.NotEmpty(run.GeneratorDiagnostics);
    }

    [Fact]
    public void Invalid_ids_are_left_out_of_the_catalog()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct RateId(decimal Value);
            """);

        var catalog = run.Source("Banking.Domain.Shared.BankingStronglyTypedValues.g.cs");

        Assert.Contains("CustomerId", catalog, StringComparison.Ordinal);
        Assert.DoesNotContain("RateId", catalog, StringComparison.Ordinal);
    }
}
