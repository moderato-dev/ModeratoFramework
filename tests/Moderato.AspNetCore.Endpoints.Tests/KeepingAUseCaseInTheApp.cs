using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.Authorization;

namespace Moderato.AspNetCore.Endpoints.Tests;

public sealed class KeepingAUseCaseInTheApp
{
    [Fact]
    public async Task An_endpoint_of_a_use_case_that_is_only_in_the_app_takes_no_access_token()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        app.MapPost("/refunds", ([FromServices] RefundHandler handler) => handler.Handle()).AcceptAccessToken();
        IEndpointRouteBuilder routes = app;

        var refused = Assert.Throws<InvalidOperationException>(() => routes.DataSources.Single().Endpoints);

        Assert.Contains("RefundHandler is [OnlyInApp]", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_an_access_token_it_is_an_endpoint_as_any_other()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        app.MapPost("/refunds", ([FromServices] RefundHandler handler) => handler.Handle());
        app.MapPost("/notes", ([FromServices] NoteHandler handler) => handler.Handle()).RequireAccessToken();
        IEndpointRouteBuilder routes = app;

        Assert.Equal(2, routes.DataSources.Single().Endpoints.Count);
    }
}

[OnlyInApp]
public sealed class RefundHandler
{
    public string Handle() => $"refunded by {this}";
}

public sealed class NoteHandler
{
    public string Handle() => $"noted by {this}";
}
