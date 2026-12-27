using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Idempotency.Abstractions;
using Moderato.Idempotency.EntityFrameworkCore.Tests.Fixtures;

namespace Moderato.Idempotency.EntityFrameworkCore.Tests;

public sealed class RegisteringTheEntityFrameworkIdempotencyStore
{
    private const string Unused = "Server=unused;Database=unused;TrustServerCertificate=True";

    [Fact]
    public void Registers_the_modules_store_keyed_by_module_name_and_scoped()
    {
        var services = new ServiceCollection().AddEntityFrameworkIdempotency<OrdersDbContext>("orders");

        Assert.Equal(
            ServiceLifetime.Scoped,
            Assert.Single(
                services,
                d => d.ServiceType == typeof(IIdempotencyStore) && Equals(d.ServiceKey, "orders")).Lifetime);
    }

    [Theory]
    [InlineData("Orders")]
    [InlineData("order-service")]
    [InlineData("")]
    public void Rejects_a_module_name_that_is_not_camelCase(string module) =>
        Assert.Throws<ArgumentException>(
            () => new ServiceCollection().AddEntityFrameworkIdempotency<OrdersDbContext>(module));

    [Fact]
    public void Rejects_a_second_registration_for_the_same_module()
    {
        var services = new ServiceCollection().AddEntityFrameworkIdempotency<OrdersDbContext>("orders");

        Assert.Throws<InvalidOperationException>(
            () => services.AddEntityFrameworkIdempotency<OrdersDbContext>("orders"));
    }

    [Fact]
    public void Resolves_the_store_over_the_scopes_DbContext()
    {
        using var provider = Build(options => options.UseSqlServer(Unused));
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredKeyedService<IIdempotencyStore>("orders"));
    }

    [Fact]
    public void Waits_one_second_for_a_lock_by_default()
    {
        using var provider = Build(options => options.UseSqlServer(Unused));

        Assert.Equal(
            TimeSpan.FromSeconds(1),
            provider.GetRequiredService<IOptions<EntityFrameworkIdempotencyOptions>>().Value.LockTimeout);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(60_001)]
    public void Rejects_a_lock_timeout_outside_1_ms_to_1_minute(int milliseconds)
    {
        using var provider = Build(
            options => options.UseSqlServer(Unused),
            services => services.Configure<EntityFrameworkIdempotencyOptions>(
                o => o.LockTimeout = TimeSpan.FromMilliseconds(milliseconds)));

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<EntityFrameworkIdempotencyOptions>>().Value);
    }

    [Fact]
    public async Task Refuses_a_DbContext_with_a_retrying_execution_strategy()
    {
        using var provider = Build(options => options.UseSqlServer(Unused, sql => sql.EnableRetryOnFailure()));
        await using var scope = provider.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredKeyedService<IIdempotencyStore>("orders");
        var request = new IdempotencyRequest(
            new IdempotencyKey(null, null, "POST /orders", "key-1"),
            "hash",
            DateTimeOffset.UnixEpoch);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.BeginAsync(request, TestContext.Current.CancellationToken));

        Assert.Contains("EnableRetryOnFailure", exception.Message, StringComparison.Ordinal);
    }

    private static ServiceProvider Build(
        Action<DbContextOptionsBuilder> database,
        Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddDbContext<OrdersDbContext>(database);
        services.AddEntityFrameworkIdempotency<OrdersDbContext>("orders");
        configure?.Invoke(services);
        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
