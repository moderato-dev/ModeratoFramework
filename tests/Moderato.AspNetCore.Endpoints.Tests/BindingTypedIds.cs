using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Moderato.AspNetCore.Endpoints.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests;

/// <summary>
/// Typed IDs in routes and contracts, primitives on the wire (<c>AddModeratoEndpoints</c> + the module's
/// <c>AddStronglyTypedValues</c>).
/// </summary>
public sealed class BindingTypedIds : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync();
        _client = _app.ClientWith(BankingPermissions.AccountsRead, BankingPermissions.AccountsOpen);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task A_route_value_binds_to_the_typed_id_and_is_written_as_a_number()
    {
        using var response = await _client.GetAsync(
            new Uri("/api/banking/customers/42", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(42, body.RootElement.GetProperty("customerId").GetInt64());
    }

    [Fact]
    public async Task A_number_in_the_body_binds_to_the_typed_id()
    {
        using var response = await _client.PutAsJsonAsync(
            new Uri("/api/banking/customers", UriKind.Relative),
            new { customerId = 7, name = "Jan" },
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Contains(
            "\"customerId\":7",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_route_value_that_is_no_id_is_a_bad_request()
    {
        using var response = await _client.GetAsync(
            new Uri("/api/banking/customers/abc", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
    }
}
