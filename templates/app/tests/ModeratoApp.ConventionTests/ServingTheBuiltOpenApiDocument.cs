using Moderato.AspNetCore.OpenApi;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// <c>openapi/ModeratoApp.Host.json</c> is written by <c>dotnet build</c> (Production, no connection strings) and
/// committed; clients are generated from it. The running host must serve the same document: a registration that depends
/// on the environment or on configuration would make the committed file lie. That the file is committed after the build
/// is CI's <c>git diff --exit-code -- '**/openapi/*.json'</c> (Moderato.AspNetCore.OpenApi, "Drift check").
/// </summary>
public sealed class ServingTheBuiltOpenApiDocument(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public async Task The_document_written_at_build_is_the_one_the_host_serves()
    {
        var built = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "openapi", "ModeratoApp.Host.json"),
            TestContext.Current.CancellationToken);

        var served = await OpenApiDocuments.GetJsonAsync(
            host.Services,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(Normalize(built), Normalize(served));
    }

    private static string Normalize(string json) => json.ReplaceLineEndings("\n").Trim();
}
