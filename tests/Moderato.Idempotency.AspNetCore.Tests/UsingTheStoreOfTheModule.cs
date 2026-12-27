using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Idempotency.Abstractions;
using Moderato.Modularity;
using Moderato.Testing.Integration;

namespace Moderato.Idempotency.AspNetCore.Tests;

/// <summary>
/// <c>app.MapModules()</c>: the endpoints of a module use the module's store (keyed by module name, its DbContext)
/// without naming it; an explicit <c>WithIdempotencyStore</c> wins; a module without its own store uses the default
/// store in Development and fails the start elsewhere (its keys would not commit with its changes).
/// </summary>
public sealed class UsingTheStoreOfTheModule
{
    private const string Endpoint = "POST /api/banking/accounts";

    private readonly Accounts _accounts = new();
    private readonly InMemoryIdempotencyStore _banking = new(TestApp.NewClock());
    private readonly InMemoryIdempotencyStore _explicit = new(TestApp.NewClock());

    [Fact]
    public async Task Claims_the_key_in_the_store_keyed_by_the_module_name()
    {
        await using var app = await StartAsync(
            services => services.AddKeyedSingleton<IIdempotencyStore>("banking", _banking));

        await PostAsync(app, "/api/banking/accounts", "key-1");

        Assert.Equal(IdempotencyClaimStatus.KeyReused, await ClaimAsync(_banking, Endpoint, "key-1"));
        Assert.Equal(
            IdempotencyClaimStatus.Claimed,
            await ClaimAsync(app.Services.GetRequiredService<InMemoryIdempotencyStore>(), Endpoint, "key-1"));
    }

    [Fact]
    public async Task Prefers_the_store_named_on_the_endpoint()
    {
        await using var app = await StartAsync(services => services
            .AddKeyedSingleton<IIdempotencyStore>("banking", _banking)
            .AddKeyedSingleton<IIdempotencyStore>("archive", _explicit));

        await PostAsync(app, "/api/banking/archived-accounts", "key-1");

        Assert.Equal(
            IdempotencyClaimStatus.KeyReused,
            await ClaimAsync(_explicit, "POST /api/banking/archived-accounts", "key-1"));
        Assert.Equal(
            IdempotencyClaimStatus.Claimed,
            await ClaimAsync(_banking, "POST /api/banking/archived-accounts", "key-1"));
    }

    [Fact]
    public async Task In_Development_a_module_without_its_own_store_uses_the_default_store()
    {
        await using var app = await StartAsync(environment: "Development");

        await PostAsync(app, "/api/banking/accounts", "key-1");

        Assert.Equal(
            IdempotencyClaimStatus.KeyReused,
            await ClaimAsync(app.Services.GetRequiredService<InMemoryIdempotencyStore>(), Endpoint, "key-1"));
    }

    [Theory]
    [InlineData("Testing")]
    [InlineData("Staging")]
    public async Task Outside_Development_a_module_without_its_own_store_fails_the_start(string environment)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(environment: environment));

        Assert.Contains(Endpoint, exception.Message, StringComparison.Ordinal);
        Assert.Contains("'banking'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("AddEntityFrameworkIdempotency", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("archived-accounts", exception.Message, StringComparison.Ordinal);
    }

    private Task<TestApp> StartAsync(Action<IServiceCollection>? services = null, string environment = "Testing") =>
        TestApp.StartAsync(
        app => app.MapModules(),
        collection =>
        {
            collection.AddSingleton(_accounts);
            services?.Invoke(collection);
        },
        host: builder => builder.AddModule<BankingModule>(),
        environment: environment);

    private static async Task PostAsync(TestApp app, string uri, string key)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, UriKind.Relative))
        {
            Content = JsonContent.Create(new OpenAccountRequest("Savings"))
        };
        using var response = await client.SendAsync(
            request.WithIdempotencyKey(key),
            TestContext.Current.CancellationToken);
        await response.AssertCreatedAsync();
    }

    // The same key for another request: KeyReused when the store holds the first one, Claimed when it never saw it.
    private static async Task<IdempotencyClaimStatus> ClaimAsync(
        InMemoryIdempotencyStore store,
        string endpoint,
        string key) =>
        (await store.BeginAsync(
            new IdempotencyRequest(
                new IdempotencyKey(Guid.Parse(TestTenants.Acme), "user-1", endpoint, key),
                "another-request",
                DateTimeOffset.MaxValue),
            TestContext.Current.CancellationToken)).Status;

    private sealed class BankingModule : IModule, IModuleWithEndpoints
    {
        public string Name => "banking";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void MapEndpoints(IEndpointRouteBuilder app)
        {
            app.MapPost(
                "/accounts",
                (
                    OpenAccountRequest request,
                    Accounts accounts) => accounts.OpenAsync(0, request)).RequireIdempotencyKey();
            app.MapPost(
                "/archived-accounts",
                (OpenAccountRequest request, Accounts accounts) => accounts.OpenAsync(0, request))
                .RequireIdempotencyKey()
                .WithIdempotencyStore("archive");
        }
    }
}
