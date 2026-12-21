using System.Text.Json;
using Moderato.AspNetCore.OpenApi;

namespace Ticketing.ConventionTests;

/// <summary>
/// The generated client (orval) is one function per <c>operationId</c> and refuses a document whose operations share an
/// <c>operationId</c>; GET and HEAD of one route do.
/// </summary>
public sealed class GeneratingATypedClientFromTheOpenApiDocument(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public async Task Every_operation_has_its_own_operation_id()
    {
        var json = await OpenApiDocuments.GetJsonAsync(
            host.Services,
            cancellationToken: TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);

        var ids = document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject())
            .Where(
                operation => operation.Value.ValueKind == JsonValueKind.Object && operation.Value.TryGetProperty(
                    "operationId",
                    out _))
            .Select(operation => operation.Value.GetProperty("operationId").GetString())
            .ToList();

        Assert.Equal(ids.Distinct().Count(), ids.Count);
    }
}
