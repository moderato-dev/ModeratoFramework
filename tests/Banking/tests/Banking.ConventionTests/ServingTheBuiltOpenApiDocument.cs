using Moderato.AspNetCore.OpenApi;

namespace Banking.ConventionTests;

public sealed class ServingTheBuiltOpenApiDocument(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public async Task The_document_written_at_build_is_the_one_the_host_serves()
    {
        var built = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "openapi", "Banking.Host.json"),
            TestContext.Current.CancellationToken);

        var served = await OpenApiDocuments.GetJsonAsync(
            host.Services,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(Normalize(built), Normalize(served));
    }

    private static string Normalize(string json) => json.ReplaceLineEndings("\n").Trim();
}
