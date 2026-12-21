using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.Results;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>
/// <c>ToOk</c>, <c>ToCreated</c>, <c>ToNoContent</c> and <c>ToResult</c>: success becomes its typed result, an error
/// its problem (by kind, or by an override through <see cref="Problems"/>), so an endpoint stays one expression.
/// </summary>
public sealed class TurningResultsIntoResponses : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync(map: app =>
        {
            app.MapGet("/accounts/{accountId}/name", ([FromRoute] long accountId) => NameOf(accountId).ToOk());
            app.MapGet("/accounts/{accountId}/etag", ([FromRoute] long accountId) =>
                NameOf(accountId).ToResult(name => TypedResults.Ok(name.ToUpperInvariant())));
            app.MapDelete("/accounts/{accountId}", ([FromRoute] long accountId) => Close(accountId).ToNoContent());
            app.MapPost("/accounts/{accountId}/name", ([FromRoute] long accountId) =>
                Rename(accountId).ToNoContent(error => error switch
                {
                    InvalidAccountNameError e => Problems.Validation(e, nameof(OpenAccountRequest.Name)),
                    _ => Problems.From(error),
                }));
            app.MapPost("/accounts/{accountId}/status", ([FromRoute] long accountId) =>
                Close(accountId).ToNoContent(error => Problems.Create(error, StatusCodes.Status410Gone)));
        });
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task ToOk_answers_200_with_the_value()
    {
        using var response = await _client.GetAsync(
            new Uri("/accounts/1/name", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(
            "Savings",
            await response.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ToOk_answers_an_error_with_the_problem_of_its_kind()
    {
        using var response = await _client.GetAsync(
            new Uri("/accounts/404/name", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "customers.not-found");
    }

    [Fact]
    public async Task ToCreated_answers_201_with_the_location_of_the_named_route()
    {
        using var response = await _client.PostAsJsonAsync(
            new Uri("/banking/customers/1/accounts", UriKind.Relative),
            new { name = "Holiday savings" },
            TestContext.Current.CancellationToken);

        var location = await response.AssertCreatedAsync();
        Assert.EndsWith(
            $"/banking/accounts/{OpenAccountHandler.OpenedAccountId}",
            location.OriginalString,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ToResult_answers_what_the_success_function_returns()
    {
        using var response = await _client.GetAsync(
            new Uri("/accounts/1/etag", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.Equal(
            "SAVINGS",
            await response.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ToNoContent_answers_204()
    {
        using var response = await _client.DeleteAsync(
            new Uri("/accounts/1", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ToNoContent_answers_an_error_with_the_problem_of_its_kind()
    {
        using var response = await _client.DeleteAsync(
            new Uri("/accounts/409", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "accounts.closed");
    }

    [Fact]
    public async Task An_override_names_the_field_and_leaves_the_other_errors_to_their_kind()
    {
        using var invalid = await _client.PostAsync(
            new Uri("/accounts/400/name", UriKind.Relative),
            null,
            TestContext.Current.CancellationToken);
        using var notFound = await _client.PostAsync(
            new Uri("/accounts/404/name", UriKind.Relative),
            null,
            TestContext.Current.CancellationToken);

        var problem = await invalid.AssertValidationProblemAsync(nameof(OpenAccountRequest.Name));
        Assert.Equal("accounts.name-invalid", problem.GetCode());
        await notFound.AssertProblemAsync(HttpStatusCode.NotFound, "customers.not-found");
    }

    [Fact]
    public async Task An_override_can_choose_the_status()
    {
        using var response = await _client.PostAsync(
            new Uri("/accounts/409/status", UriKind.Relative),
            null,
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.Gone, "accounts.closed");
    }

    private static Task<Result<string, CustomerNotFoundError>> NameOf(long accountId) =>
        Task.FromResult<Result<string, CustomerNotFoundError>>(
        accountId == 404 ? new CustomerNotFoundError(accountId) : "Savings");

    private static Task<Result<AccountClosedError>> Close(long accountId) =>
        Task.FromResult<Result<AccountClosedError>>(
        accountId == 409 ? new AccountClosedError(accountId) : Result.Ok());

    private static Task<Result<RenameError>> Rename(long accountId) =>
        Task.FromResult<Result<RenameError>>(accountId switch
        {
            400 => (RenameError)new InvalidAccountNameError(AccountNameProblem.Empty),
            404 => (RenameError)new CustomerNotFoundError(accountId),
            _ => Result.Ok(),
        });
}
