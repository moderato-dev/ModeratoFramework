using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;

namespace Moderato.Modules.AuthorizationServer.Tests;

public sealed class DescribingTheApi
{
    private const string Rewrite = "MODERATO_WRITE_OPENAPI";

    // The client of @moderato-dev/module-authorization-server is generated from this file.
    [Fact]
    public async Task The_document_of_the_modules_frontend_is_up_to_date()
    {
        var file = Path.Combine(
            RepositoryRoot(),
            "src/dotnet/Modules/AuthorizationServer/web/openapi/authorization-server.json");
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
            $"The API of the authorization server changed. Run this test with {Rewrite}=1, then `pnpm --filter "
            + "@moderato-dev/module-authorization-server run generate` and `pnpm format`.");
    }

    private static WebApplication Build()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Bff:Authority"] = "https://idp.test/",
            ["Moderato:Bff:ClientId"] = "app",
            ["Moderato:MultiTenancy:Tenants:0:Id"] = TestTenants.Acme,
            ["Moderato:MultiTenancy:Tenants:0:Slug"] = "acme",
            ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
            ["Moderato:AuthorizationServer:RememberTokenCheckFor"] = "00:00:30",
            ["Moderato:AuthorizationServer:MaximumLifetimes:AccessToken"] = "01:00:00",
            ["Moderato:AuthorizationServer:MaximumLifetimes:RefreshToken"] = "30.00:00:00",
            ["Moderato:AuthorizationServer:MaximumLifetimes:UnusedRefreshToken"] = "14.00:00:00",
        });
        builder.Services.AddKeyedSingleton<IDistributedCache>(
            BffDefaults.SessionStoreKey,
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoETags();
        builder.Services.AddAuthorization();
        builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Moderato.Modules.AuthorizationServer";
            return Task.CompletedTask;
        }));
        builder.Services.AddModeratoOpenApi();
        builder.AddModeratoBff();
        builder.AddModeratoIdentity(identity => identity.UseInMemoryAppUserStore());
        builder.AddAuthorizationServerModule(server => server
            .UseSqlServer("Server=none")
            .UseMcpClients(mcp => mcp.Policy = McpClientPolicy.None)
            .UseConsentMemory(ConsentMemory.AlwaysAsk)
            .UseNewConnectionNotice(NewConnectionNotice.None));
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
