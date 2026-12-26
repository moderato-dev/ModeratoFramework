using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Idempotency.Abstractions;
using Moderato.Testing.Integration;

namespace Moderato.Idempotency.AspNetCore.Tests;

/// <summary>
/// Retention, the in-flight retry hint, the store per module, and the setup mistakes that fail loudly.
/// </summary>
public sealed class ConfiguringIdempotency
{
    private readonly Accounts _accounts = new();

    [Fact]
    public async Task Keeps_keys_for_the_configured_retention()
    {
        await using var app = await TestApp.StartAsync(
            MapCreate,
            services => services.Configure<IdempotencyOptions>(o => o.Retention = TimeSpan.FromHours(1)));
        using var client = app.CreateClient();
        using var first = await PostAsync(client, "key-1");
        app.Time.Advance(TimeSpan.FromHours(1));

        using var second = await PostAsync(client, "key-1");

        Assert.Equal(2, _accounts.Runs);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Refuses_a_retention_that_is_not_positive(int hours)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            TestApp.StartAsync(
                MapCreate,
                services => services.Configure<IdempotencyOptions>(o => o.Retention = TimeSpan.FromHours(hours))));

        Assert.Contains(nameof(IdempotencyOptions.Retention), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Uses_the_store_named_on_the_endpoint_for_its_module()
    {
        var banking = new InMemoryIdempotencyStore(TestApp.NewClock());
        await using var app = await TestApp.StartAsync(
            app => app.MapGroup("/banking").WithIdempotencyStore("banking").MapPost(
                "/accounts",
                (OpenAccountRequest request) => _accounts.OpenAsync(0, request)).RequireIdempotencyKey(),
            services => services.AddKeyedSingleton<IIdempotencyStore>("banking", banking));
        using var client = app.CreateClient();
        using var first = await PostAsync(client, "key-1", "/banking/accounts");

        var claim = await banking.BeginAsync(
            new IdempotencyRequest(
                new IdempotencyKey(Guid.Parse(TestTenants.Acme), "user-1", "POST /banking/accounts", "key-1"),
                "x",
                DateTimeOffset.MaxValue),
            TestContext.Current.CancellationToken);

        Assert.Equal(IdempotencyClaimStatus.KeyReused, claim.Status);
    }

    [Fact]
    public async Task Refuses_an_endpoint_that_requires_a_key_when_the_middleware_is_missing()
    {
        await using var app = await TestApp.StartAsync(MapCreate, isIdempotencyUsed: false);
        using var client = app.CreateClient();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => PostAsync(client, "key-1"));

        Assert.Contains("UseModeratoIdempotency", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Writes_its_problems_through_the_registered_problem_details_service()
    {
        await using var app = await TestApp.StartAsync(MapCreate, services => services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context => context.ProblemDetails.Extensions["customized"] = true));
        using var client = app.CreateClient();

        using var response = await PostAsync(client, key: null);

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, IdempotencyProblemCodes.KeyMissing);
        Assert.True(problem.Extensions.ContainsKey("customized"));
    }

    private void MapCreate(WebApplication app) =>
        app.MapPost(
            "/accounts",
            (OpenAccountRequest request) => _accounts.OpenAsync(0, request)).RequireIdempotencyKey();

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string? key, string uri = "/accounts")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, UriKind.Relative))
        {
            Content = JsonContent.Create(new OpenAccountRequest("Savings"))
        };
        if (key is not null)
            request.WithIdempotencyKey(key);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
