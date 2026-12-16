namespace Moderato.Ids.Generators.Tests;

/// <summary>
/// Catalog = <c>&lt;assembly name&gt;.&lt;Module&gt;StronglyTypedIds</c>. Module = the segment before the first layer segment
/// (Domain, Contracts, Application, Infrastructure, Api, Host), otherwise the last segment.
/// </summary>
public sealed class NamingTheCatalog
{
    [Theory]
    [InlineData("Banking.Domain.Shared", "Banking.Domain.Shared.BankingStronglyTypedIds")]
    [InlineData("Banking.Domain", "Banking.Domain.BankingStronglyTypedIds")]
    [InlineData("Banking.Contracts", "Banking.Contracts.BankingStronglyTypedIds")]
    [InlineData("Acme.Banking.Domain.Shared", "Acme.Banking.Domain.Shared.BankingStronglyTypedIds")]
    [InlineData("Acme.Payments.Infrastructure.EfCore", "Acme.Payments.Infrastructure.EfCore.PaymentsStronglyTypedIds")]
    [InlineData("Ordering", "Ordering.OrderingStronglyTypedIds")]
    [InlineData("Acme.Ordering", "Acme.Ordering.OrderingStronglyTypedIds")]
    [InlineData("my-app.Domain", "my_app.Domain.my_appStronglyTypedIds")]
    [InlineData("1st.Domain", "_1st.Domain._1stStronglyTypedIds")]
    public void Catalog_name_follows_the_assembly_name(string assemblyName, string expectedCatalog)
    {
        var run = GeneratorHarness.Run(
            """
            namespace Sample;

            [Moderato.Ids.StronglyTypedId]
            public readonly partial record struct SampleId(int Value);
            """,
            assemblyName);

        Assert.Empty(run.CompilationProblems);
        Assert.NotNull(run.Compilation.GetTypeByMetadataName(expectedCatalog));
    }
}
