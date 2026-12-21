using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modularity;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures;

public sealed class BankingModule : IModule, IModuleWithEndpoints
{
    public string Name => "banking";

    public void Install(IServiceCollection services, IConfiguration configuration) =>
        services.AddStronglyTypedValues(TestsStronglyTypedValues.Catalog);

    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<OpenAccountEndpoint>()
        .Map<EligibleCustomersEndpoint>()
        .Map<ListCustomersEndpoint>()
        .Map<GetTicketEndpoint>();
}

/// <summary>The host as the template writes it, on the test server.</summary>
public static class BankingApi
{
    public static async Task<WebApplication> StartAsync(Action<OpenApiOptions>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddOpenApi("v1");
        builder.Services.AddModeratoOpenApi(configure: configure);
        builder.AddModule<BankingModule>();

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.MapModules();
        app.MapModeratoOpenApi();

        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    public static Task<OpenApiDocument> DocumentAsync(this WebApplication app) =>
        OpenApiDocuments.GetAsync(app.Services, cancellationToken: TestContext.Current.CancellationToken);

    public static OpenApiSchema Component(this OpenApiDocument document, string name) =>
        Assert.IsType<OpenApiSchema>(document.Components?.Schemas?[name]);

    public static OpenApiSchema Property(this OpenApiSchema schema, string name) =>
        Assert.IsType<OpenApiSchema>(schema.Properties?[name]);

    public static System.Text.Json.Nodes.JsonNode? FirstExample(this OpenApiSchema schema) =>
        schema.Examples?.FirstOrDefault();

    public static OpenApiOperation Operation(this OpenApiDocument document, string path, string method) =>
        document.Paths[path].Operations![new HttpMethod(method)];

    public static OpenApiParameter Parameter(this OpenApiOperation operation, string name) =>
        Assert.IsType<OpenApiParameter>(operation.Parameters!.Single(parameter => parameter.Name == name));
}
