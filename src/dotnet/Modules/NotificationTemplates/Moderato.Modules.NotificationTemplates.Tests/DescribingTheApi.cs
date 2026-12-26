using System.Text.Json.Nodes;
using Moderato.AspNetCore.OpenApi;
using Moderato.Modules.NotificationTemplates.Tests.Fixtures;

namespace Moderato.Modules.NotificationTemplates.Tests;

public sealed class DescribingTheApi
{
    private const string Rewrite = "MODERATO_WRITE_OPENAPI";

    // The client of @moderato-dev/module-notification-templates is generated from this file.
    [Fact]
    public async Task The_document_of_the_modules_frontend_is_up_to_date()
    {
        var file = Path.Combine(
            RepositoryRoot(),
            "src/dotnet/Modules/NotificationTemplates/web/openapi/notification-templates.json");
        await using var app = ShopApp.BuildForDocument();
        await app.StartAsync(TestContext.Current.CancellationToken);

        var served = await OpenApiDocuments.GetJsonAsync(
            app.Services,
            cancellationToken: TestContext.Current.CancellationToken);

        if (Environment.GetEnvironmentVariable(Rewrite) == "1")
            await File.WriteAllTextAsync(file, served, TestContext.Current.CancellationToken);
        var written = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(written), JsonNode.Parse(served)),
            $"The API of the notification template module changed. Run this test with {Rewrite}=1, then `pnpm --filter "
            + "@moderato-dev/module-notification-templates run generate`.");
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Moderato.slnx")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("Moderato.slnx is not above the test output.");
    }
}
