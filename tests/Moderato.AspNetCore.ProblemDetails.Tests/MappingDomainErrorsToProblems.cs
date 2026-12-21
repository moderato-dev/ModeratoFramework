using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Moderato.AspNetCore.ProblemDetails.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.ProblemDetails.Tests;

/// <summary>
/// The open-account endpoint of the skill example: each error of the union becomes its status and Problem Details.
/// </summary>
public sealed class MappingDomainErrorsToProblems : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await BankingApi.StartAsync();
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Success_is_201_with_its_location()
    {
        using var response = await OpenAccountAsync(customerId: 1, "Holiday savings");

        var location = await response.AssertCreatedAsync();
        Assert.EndsWith(
            $"/banking/accounts/{OpenAccountHandler.OpenedAccountId}",
            location.OriginalString,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Business_rule_is_422_with_code_message_key_parameters_and_translated_detail()
    {
        using var response = await OpenAccountAsync(OpenAccountHandler.FullCustomer, "Holiday savings");

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "accounts.max-reached");
        Assert.Equal("At most 5 accounts; you have 5.", problem.Detail);
        Assert.Equal("accounts.max-reached", problem.Extensions["messageKey"]?.ToString());
        Assert.Equal(5, problem.GetParameter<int>("maximum"));
        Assert.Equal(5, problem.GetParameter<int>("actual"));
    }

    [Fact]
    public async Task Type_links_to_the_error_documentation()
    {
        using var response = await OpenAccountAsync(OpenAccountHandler.BlockedCustomer, "Holiday savings");

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "customers.blocked");
        Assert.Equal(BankingApi.ErrorDocs + "customers.blocked", problem.Type);
    }

    [Fact]
    public async Task Every_problem_carries_the_trace_id()
    {
        using var response = await OpenAccountAsync(OpenAccountHandler.UnknownCustomer, "Holiday savings");

        var problem = await response.AssertProblemAsync(HttpStatusCode.NotFound, "customers.not-found");
        Assert.False(string.IsNullOrEmpty(problem.GetTraceId()));
    }

    [Fact]
    public async Task Concurrency_conflict_is_409_translated_by_the_framework()
    {
        using var response = await OpenAccountAsync(OpenAccountHandler.ConflictingCustomer, "Holiday savings");

        var problem = await response.AssertProblemAsync(HttpStatusCode.Conflict, "concurrency.conflict");
        Assert.Equal("Someone else changed this data in the meantime. Reload it and try again.", problem.Detail);
    }

    [Fact]
    public async Task Domain_validation_error_is_400_on_the_field_like_data_annotations()
    {
        using var response = await OpenAccountAsync(customerId: 1, OpenAccountHandler.ReservedName);

        var problem = await response.AssertValidationProblemAsync(nameof(OpenAccountRequest.Name));
        Assert.Equal(["The account name is not valid."], problem.Errors[nameof(OpenAccountRequest.Name)]);
        Assert.Equal("accounts.name-invalid", problem.GetCode());
        Assert.Equal("invalidCharacters", problem.GetParameter<string>("reason"));
    }

    [Fact]
    public async Task Detail_follows_the_request_culture()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"/banking/customers/{OpenAccountHandler.FullCustomer}/accounts", UriKind.Relative))
        {
            Content = JsonContent.Create(new { name = "Vakantie" }),
        };
        request.Headers.AcceptLanguage.ParseAdd("nl-BE,nl;q=0.9");

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "accounts.max-reached");
        Assert.Equal("Maximaal 5 rekeningen; u hebt er 5.", problem.Detail);
    }

    private Task<HttpResponseMessage> OpenAccountAsync(long customerId, string name) =>
        _client.PostAsJsonAsync(
            new Uri($"/banking/customers/{customerId}/accounts", UriKind.Relative),
            new { name },
            TestContext.Current.CancellationToken);
}
