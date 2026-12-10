namespace Moderato.Ids.Generators.Tests;

/// <summary>
/// Catalog = <c>&lt;assembly name&gt;.&lt;Module&gt;Ids</c>. Module = the segment before the first layer segment
/// (Domain, Contracts, Application, Infrastructure, Api, Host), otherwise the last segment.
/// </summary>
public sealed class NamingTheCatalog
{
    [Theory]
    [InlineData("Banking.Domain.Shared", "Banking.Domain.Shared.BankingIds")]
    [InlineData("Banking.Domain", "Banking.Domain.BankingIds")]
    [InlineData("Banking.Contracts", "Banking.Contracts.BankingIds")]
    [InlineData("Acme.Banking.Domain.Shared", "Acme.Banking.Domain.Shared.BankingIds")]
    [InlineData("Acme.Payments.Infrastructure.EfCore", "Acme.Payments.Infrastructure.EfCore.PaymentsIds")]
    [InlineData("Ordering", "Ordering.OrderingIds")]
    [InlineData("Acme.Ordering", "Acme.Ordering.OrderingIds")]
    [InlineData("my-app.Domain", "my_app.Domain.my_appIds")]
    [InlineData("1st.Domain", "_1st.Domain._1stIds")]
    public void Catalog_name_follows_the_assembly_name(string assemblyName, string expectedCatalog)
    {
        var run = GeneratorHarness.Run(
            """
            namespace Sample;

            [Moderato.Ids.Id]
            public readonly partial record struct SampleId(int Value);
            """,
            assemblyName);

        Assert.Empty(run.CompilationProblems);
        Assert.NotNull(run.Compilation.GetTypeByMetadataName(expectedCatalog));
    }
}
