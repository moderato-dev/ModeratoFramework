using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.AspNetCore.Tests;

public sealed class MappingAnAuditedRead
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ends_the_scope_when_the_handler_throws()
    {
        await using var app = await StartAsync(
            "audit.statements.viewed",
            IResult (long id) => throw new InvalidOperationException("Boom."));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.Client.GetAsync(new Uri("/statements/7", UriKind.Relative), Token));

        Assert.True(Assert.Single(app.Scopes.Begun).IsEnded);
    }

    [Theory]
    [InlineData("statements.viewed")]
    [InlineData("audit.")]
    [InlineData("")]
    public async Task Refuses_a_key_that_is_not_an_audit_key(string key)
    {
        var exception = await Assert.ThrowsAnyAsync<ArgumentException>(
            () => StartAsync(key, (long id) => TypedResults.NoContent()));

        Assert.Equal("key", exception.ParamName);
    }

    [Fact]
    public async Task Refuses_a_parameter_type_the_endpoint_does_not_take_exactly_once()
    {
        await using var app = await StartAsync(
            "audit.statements.viewed",
            (string id) => TypedResults.NoContent());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.Client.GetAsync(new Uri("/statements/7", UriKind.Relative), Token));

        Assert.Contains("Int64", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Documents_the_audit_key_in_the_endpoint_metadata()
    {
        await using var app = await StartAsync("audit.statements.viewed", (long id) => TypedResults.NoContent());

        var endpoint = Assert.Single(app.Endpoints.OfType<RouteEndpoint>());

        Assert.Equal("audit.statements.viewed", endpoint.Metadata.GetRequiredMetadata<AuditedMetadata>().Key);
    }

    private static Task<TestApp> StartAsync(string key, Delegate handler) => TestApp.StartAsync(
        app => app.MapGet("/statements/{id}", handler)
            .AuditedRead(key, "banking", "statement", (long id) => new() { ["statementId"] = id }),
        services => services.AddAuditPolicy(
            "banking",
            AuditLevel.Basic,
            banking => banking.Entity("statement", AuditLevel.Reads)));
}
