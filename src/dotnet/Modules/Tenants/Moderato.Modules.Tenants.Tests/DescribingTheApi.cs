using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Tenants.Tests;

public sealed class DescribingTheApi
{
    private const string Rewrite = "MODERATO_WRITE_OPENAPI";

    // The client of @moderato-dev/module-tenants is generated from this file.
    [Fact]
    public async Task The_document_of_the_modules_frontend_is_up_to_date()
    {
        var file = Path.Combine(RepositoryRoot(), "src/dotnet/Modules/Tenants/web/openapi/tenants.json");
        await using var app = Build();
        await app.StartAsync(TestContext.Current.CancellationToken);

        var served = await OpenApiDocuments.GetJsonAsync(
            app.Services,
            cancellationToken: TestContext.Current.CancellationToken);

        if (Environment.GetEnvironmentVariable(Rewrite) == "1")
            await File.WriteAllTextAsync(file, served, TestContext.Current.CancellationToken);
        var written = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(written), JsonNode.Parse(served)),
            $"The API of the tenant module changed. Run this test with {Rewrite}=1, then `pnpm --filter "
            + "@moderato-dev/module-tenants run generate` and `pnpm format`.");
    }

    private static WebApplication Build()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoETags();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddAuthorization();
        builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Moderato.Modules.Tenants";
            return Task.CompletedTask;
        }));
        builder.Services.AddModeratoOpenApi();
        builder.AddModeratoMessaging(
            messaging => messaging.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        builder.AddTenantsModule(
            tenants => tenants.UseSqlServer("Server=none").CreatedByPlatformAdmins().ReserveOldSlugs());
        var app = builder.Build();
        app.MapModules();
        return app;
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Moderato.slnx")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("Moderato.slnx is not above the test output.");
    }
}
