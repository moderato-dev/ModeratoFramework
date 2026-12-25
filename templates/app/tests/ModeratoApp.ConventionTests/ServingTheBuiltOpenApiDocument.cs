using Moderato.AspNetCore.OpenApi;

namespace ModeratoApp.ConventionTests;

public sealed class ServingTheBuiltOpenApiDocument(
    AppHost host
) : IClassFixture<AppHost>
{
    private const string CombinedFile = "ModeratoApp.Host";

    private static readonly string Folder = Path.Combine(AppRootLocation.AppRoot(), "src", CombinedFile, "openapi");

    [Fact]
    public async Task The_documents_written_at_build_are_the_ones_the_host_serves()
    {
        await AssertServedAsBuiltAsync("v1", CombinedFile);
        foreach (var module in OpenApiDocuments.ModuleNames(host.Services))
            await AssertServedAsBuiltAsync(module, module);
    }

    [Fact]
    public void Every_document_in_the_folder_is_of_a_module_or_the_combined_one() =>
        Assert.Equal(
            [.. OpenApiDocuments.ModuleNames(host.Services).Append(CombinedFile).Order(StringComparer.Ordinal)],
            Directory.GetFiles(Folder, "*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .Order(StringComparer.Ordinal));

    private async Task AssertServedAsBuiltAsync(string documentName, string file)
    {
        var built = await File.ReadAllTextAsync(
            Path.Combine(Folder, file + ".json"),
            TestContext.Current.CancellationToken);

        var served = await OpenApiDocuments.GetJsonAsync(
            host.Services,
            documentName,
            TestContext.Current.CancellationToken);

        Assert.Equal(Normalize(built), Normalize(served));
    }

    private static string Normalize(string json) => json.ReplaceLineEndings("\n").Trim();
}
