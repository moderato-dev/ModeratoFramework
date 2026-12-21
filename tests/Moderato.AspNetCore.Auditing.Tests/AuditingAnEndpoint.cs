using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Auditing.Tests;

/// <summary>
/// <c>.Audited(key, parameters)</c>: the handler runs inside an audit scope (business action key + typed parameters,
/// ADR-0004). Parameters come from the endpoint's arguments through an explicit lambda: no reflection over request
/// types.
/// </summary>
public sealed class AuditingAnEndpoint
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Runs_the_handler_inside_a_scope_with_the_key()
    {
        await using var app = await TestApp.StartAsync(app =>
            app.MapPost("/accounts", (IAuditContext audit) => audit.Current?.Key ?? "none").Audited(
                "audit.accounts.opened"));

        using var response = await app.Client.PostAsync(new Uri("/accounts", UriKind.Relative), null, Token);

        Assert.Equal("audit.accounts.opened", await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task Takes_the_parameters_from_a_typed_argument()
    {
        await using var app = await TestApp.StartAsync(app =>
            app.MapPost(
                "/customers/{customerId:long}/accounts",
                (long customerId, OpenAccountRequest request) => TypedResults.Created())
                .Audited(
                    "audit.accounts.opened",
                    (OpenAccountRequest request) => new() { ["accountName"] = request.Name }));

        using var response = await app.Client.PostAsJsonAsync(
            new Uri("/customers/42/accounts", UriKind.Relative),
            new OpenAccountRequest("Holiday savings"),
            Token);

        await response.AssertStatusAsync(HttpStatusCode.Created);
        var scope = Assert.Single(app.Scopes.Begun);
        Assert.Equal(new Dictionary<string, AuditValue> { ["accountName"] = "Holiday savings" }, scope.Parameters);
    }

    [Fact]
    public async Task Takes_the_parameters_from_the_call_when_they_need_several_arguments()
    {
        await using var app = await TestApp.StartAsync(app =>
            app.MapPost(
                "/customers/{customerId:long}/accounts",
                (long customerId, OpenAccountRequest request) => TypedResults.Created())
                .Audited("audit.accounts.opened", call => new()
                {
                    ["customerId"] = call.GetArgument<long>(0),
                    ["accountName"] = call.GetArgument<OpenAccountRequest>(1).Name,
                }));

        using var response = await app.Client.PostAsJsonAsync(
            new Uri("/customers/42/accounts", UriKind.Relative),
            new OpenAccountRequest("Savings"),
            Token);

        var scope = Assert.Single(app.Scopes.Begun);
        Assert.Equal(
            new Dictionary<string, AuditValue> { ["customerId"] = 42L, ["accountName"] = "Savings" },
            scope.Parameters);
    }

    [Fact]
    public async Task Ends_the_scope_when_the_handler_returns()
    {
        await using var app = await TestApp.StartAsync(
            app => app.MapPost("/accounts", () => TypedResults.NoContent()).Audited("audit.accounts.opened"));

        using var response = await app.Client.PostAsync(new Uri("/accounts", UriKind.Relative), null, Token);

        Assert.True(Assert.Single(app.Scopes.Begun).IsEnded);
    }

    [Fact]
    public async Task Ends_the_scope_when_the_handler_throws()
    {
        await using var app = await TestApp.StartAsync(app =>
            app.MapPost("/accounts", IResult () => throw new InvalidOperationException("Boom.")).Audited(
                "audit.accounts.opened"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.Client.PostAsync(new Uri("/accounts", UriKind.Relative), null, Token));

        Assert.True(Assert.Single(app.Scopes.Begun).IsEnded);
    }

    [Fact]
    public async Task Makes_scopes_begun_by_the_handler_its_children()
    {
        await using var app = await TestApp.StartAsync(app => app.MapPost("/accounts", (IAuditScopeFactory scopes) =>
        {
            using var child = scopes.Begin("audit.customers.checked");
            return TypedResults.NoContent();
        }).Audited("audit.accounts.opened"));

        using var response = await app.Client.PostAsync(new Uri("/accounts", UriKind.Relative), null, Token);

        var begun = app.Scopes.Begun;
        Assert.Equal(begun[0].Id, begun[1].ParentId);
    }

    [Theory]
    [InlineData("accounts.opened")]
    [InlineData("audit.")]
    [InlineData("")]
    public async Task Refuses_a_key_that_is_not_an_audit_key_when_mapping(string key)
    {
        var exception = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            TestApp.StartAsync(app => app.MapPost("/accounts", () => TypedResults.NoContent()).Audited(key)));

        Assert.Equal("key", exception.ParamName);
    }

    [Fact]
    public async Task Refuses_a_parameter_type_the_endpoint_does_not_take_exactly_once()
    {
        await using var app = await TestApp.StartAsync(app =>
            app.MapPost("/accounts", (OpenAccountRequest request) => TypedResults.NoContent())
                .Audited("audit.accounts.opened", (long customerId) => new() { ["customerId"] = customerId }));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            app.Client.PostAsJsonAsync(
                new Uri("/accounts", UriKind.Relative),
                new OpenAccountRequest("Savings"),
                Token));

        Assert.Contains("Int64", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Documents_the_audit_key_in_the_endpoint_metadata()
    {
        await using var app = await TestApp.StartAsync(
            app => app.MapPost("/accounts", () => TypedResults.NoContent()).Audited("audit.accounts.opened"));

        var endpoint = Assert.Single(app.Endpoints.OfType<RouteEndpoint>());

        Assert.Equal("audit.accounts.opened", endpoint.Metadata.GetRequiredMetadata<AuditedMetadata>().Key);
    }

    private sealed record OpenAccountRequest(string Name);
}
