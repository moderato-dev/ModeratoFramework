using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.AspNetCore.ETags;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// Client generators need a unique <c>operationId</c> per operation and one schema per contract type.
/// </summary>
public sealed class NamingOperationsAndSchemas
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_HEAD_operation_of_a_GET_and_HEAD_endpoint_gets_its_own_operationId()
    {
        await using var app = await StartAsync(
            app => app.MapGetAndHead(
                "/seats/{id}",
                (int id) => TypedResults.Ok(new Fixtures.Catalog.Seat(id))).WithName(
                "GetSeat"));

        var document = await OpenApiDocuments.GetAsync(app.Services, cancellationToken: Cancellation);

        var operations = document.Paths["/seats/{id}"].Operations!;
        Assert.Equal("GetSeat", operations[HttpMethod.Get].OperationId);
        Assert.Equal("HeadSeat", operations[HttpMethod.Head].OperationId);
    }

    [Fact]
    public async Task Two_contract_types_with_the_same_name_from_different_modules_fail_the_document_naming_both()
    {
        await using var app = await StartAsync(app =>
        {
            app.MapGet("/catalog/seats/{id}", (int id) => TypedResults.Ok(new Fixtures.Catalog.Seat(id)));
            app.MapGet(
                "/reservations/seats/{id}",
                (int id) => TypedResults.Ok(new Fixtures.Reservations.Seat(id, IsHeld: false)));
        });

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => OpenApiDocuments.GetAsync(app.Services, cancellationToken: Cancellation));

        Assert.Contains("'Seat'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains(typeof(Fixtures.Catalog.Seat).FullName!, refusal.Message, StringComparison.Ordinal);
        Assert.Contains(typeof(Fixtures.Reservations.Seat).FullName!, refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_type_used_in_several_places_is_one_schema()
    {
        await using var app = await StartAsync(app =>
        {
            app.MapGet("/catalog/seats/{id}", (int id) => TypedResults.Ok(new Fixtures.Catalog.Seat(id)));
            app.MapPost("/catalog/seats", (Fixtures.Catalog.Seat seat) => TypedResults.Ok(seat));
        });

        var document = await OpenApiDocuments.GetAsync(app.Services, cancellationToken: Cancellation);

        Assert.Contains("Seat", document.Components!.Schemas!.Keys);
    }

    private static async Task<WebApplication> StartAsync(Action<WebApplication> map)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddOpenApi("v1");
        builder.Services.AddModeratoOpenApi();
        var app = builder.Build();
        map(app);
        app.MapModeratoOpenApi();
        await app.StartAsync(Cancellation);
        return app;
    }
}
