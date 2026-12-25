using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures.Catalog;
using Moderato.AspNetCore.OpenApi.Tests.Fixtures.Reservations;
using Moderato.Modularity;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// A document per module, so two modules may use one contract name, and a combined one for outside consumers
/// (ADR-0031).
/// </summary>
public sealed class DocumentingEachModule
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_module_document_has_only_the_operations_of_its_module()
    {
        await using var app = await StartAsync();

        var catalog = await DocumentAsync(app, "catalog");
        var reservations = await DocumentAsync(app, "seat-reservations");

        Assert.Equal(["/api/catalog/seats", "/api/catalog/seats/{id}"], catalog.Paths.Keys.Order());
        Assert.Equal(["/api/seat-reservations/seats/{id}"], reservations.Paths.Keys);
    }

    [Fact]
    public async Task Two_modules_with_one_contract_name_each_describe_their_own_type()
    {
        await using var app = await StartAsync();

        var catalog = await DocumentAsync(app, "catalog");
        var reservations = await DocumentAsync(app, "seat-reservations");

        Assert.Equal(["number"], PropertiesOf(catalog, "Seat"));
        Assert.Equal(["number", "isHeld"], PropertiesOf(reservations, "Seat"));
    }

    [Fact]
    public async Task The_combined_document_has_every_operation_and_prefixes_schemas_with_their_module()
    {
        await using var app = await StartAsync();

        var combined = await DocumentAsync(app, "v1");

        Assert.Equal(
            ["/api/catalog/seats", "/api/catalog/seats/{id}", "/api/seat-reservations/seats/{id}"],
            combined.Paths.Keys.Order());
        Assert.Equal(["number"], PropertiesOf(combined, "CatalogSeat"));
        Assert.Equal(["number", "isHeld"], PropertiesOf(combined, "SeatReservationsSeat"));
    }

    [Fact]
    public async Task A_shared_type_keeps_its_name_unless_it_holds_a_type_of_a_module()
    {
        await using var app = await StartAsync();

        var combined = await DocumentAsync(app, "v1");

        Assert.Contains("ProblemDetails", combined.Components!.Schemas!.Keys);
        Assert.Contains("CatalogPagedResultOfSeat", combined.Components.Schemas.Keys);
    }

    [Fact]
    public async Task Every_document_has_the_descriptions_of_the_XML_comments()
    {
        await using var app = await StartAsync();

        foreach (var (document, schema) in new[] { ("v1", "CatalogSeat"), ("catalog", "Seat") })
        {
            Assert.Equal(
                "A seat of a hall.",
                (await DocumentAsync(app, document)).Components!.Schemas![schema].Description);
        }
    }

    [Fact]
    public async Task The_host_serves_each_document_by_its_module_name()
    {
        await using var app = await StartAsync();

        Assert.Equal(["catalog", "seat-reservations"], OpenApiDocuments.ModuleNames(app.Services));
        foreach (var name in OpenApiDocuments.ModuleNames(app.Services))
        {
            using var response = await app.GetTestClient().GetAsync(
                new Uri($"/openapi/{name}.json", UriKind.Relative),
                Cancellation);
            Assert.True(response.IsSuccessStatusCode);
        }
    }

    [Fact]
    public async Task A_module_added_after_the_documents_fails_the_start()
    {
        await using var app = Build(builder =>
        {
            builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure));
            builder.AddModule<CatalogModule>();
        });

        var refusal = await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync(Cancellation));

        Assert.Contains("after the last module", refusal.Message, StringComparison.Ordinal);
    }

    private static Task<OpenApiDocument> DocumentAsync(WebApplication app, string name) =>
        OpenApiDocuments.GetAsync(app.Services, name, Cancellation);

    private static IEnumerable<string> PropertiesOf(OpenApiDocument document, string schema) =>
        document.Components!.Schemas![schema].Properties!.Keys;

    private static async Task<WebApplication> StartAsync()
    {
        var app = Build(builder =>
        {
            builder.AddModule<CatalogModule>();
            builder.AddModule<ReservationsModule>();
            builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure));
        });
        await app.StartAsync(Cancellation);
        return app;
    }

    private static WebApplication Build(Action<WebApplicationBuilder> addModules)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddModeratoOpenApi();
        addModules(builder);
        var app = builder.Build();
        app.MapModules();
        app.MapModeratoOpenApi();
        return app;
    }
}
