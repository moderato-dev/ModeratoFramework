namespace Moderato.StronglyTypedValues.Generators.Tests;

/// <summary>
/// Catalog = <c>&lt;assembly name&gt;.&lt;Module&gt;StronglyTypedValues</c>. Module = the segment before the first
/// layer segment (Domain, Contracts, Application, Infrastructure, Api, Host, Primitives), otherwise the last segment.
/// </summary>
public sealed class NamingTheCatalog
{
    [Theory]
    [InlineData("Banking.Domain.Shared", "Banking.Domain.Shared.BankingStronglyTypedValues")]
    [InlineData("Banking.Domain", "Banking.Domain.BankingStronglyTypedValues")]
    [InlineData("Banking.Contracts", "Banking.Contracts.BankingStronglyTypedValues")]
    [InlineData("Acme.Banking.Domain.Shared", "Acme.Banking.Domain.Shared.BankingStronglyTypedValues")]
    [InlineData(
        "Acme.Payments.Infrastructure.EfCore",
        "Acme.Payments.Infrastructure.EfCore.PaymentsStronglyTypedValues")]
    [InlineData("Moderato.MultiTenancy.Primitives", "Moderato.MultiTenancy.Primitives.MultiTenancyStronglyTypedValues")]
    [InlineData("Ordering", "Ordering.OrderingStronglyTypedValues")]
    [InlineData("Acme.Ordering", "Acme.Ordering.OrderingStronglyTypedValues")]
    [InlineData("my-app.Domain", "my_app.Domain.my_appStronglyTypedValues")]
    [InlineData("1st.Domain", "_1st.Domain._1stStronglyTypedValues")]
    public void Catalog_name_follows_the_assembly_name(string assemblyName, string expectedCatalog)
    {
        var run = GeneratorHarness.Run(
            """
            namespace Sample;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct SampleId(int Value);
            """,
            assemblyName);

        Assert.Empty(run.CompilationProblems);
        Assert.NotNull(run.Compilation.GetTypeByMetadataName(expectedCatalog));
    }
}
