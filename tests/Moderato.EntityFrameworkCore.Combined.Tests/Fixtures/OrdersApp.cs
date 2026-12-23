using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.Context;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;

/// <summary>
/// A host as an application wires it: multi-tenancy, the orders module (all EF Core packages), the invoicing module
/// that consumes its events, an audit record subscriber, in-process messaging with the relay run by hand.
/// </summary>
public sealed class OrdersApp : IAsyncDisposable
{
    private readonly IHost _host;

    private OrdersApp(IHost host, FakeTimeProvider time)
    {
        _host = host;
        Time = time;
    }

    public FakeTimeProvider Time { get; }

    public IServiceProvider Services => _host.Services;

    public static async Task<OrdersApp> StartAsync(
        string connectionString,
        Registration registration = Registration.DbContextFirst,
        Action<IServiceCollection>? services = null)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddModeratoMultiTenancy();
        builder.Services.AddOrdersModule(connectionString, registration);
        builder.Services.AddInvoicingModule(connectionString);
        services?.Invoke(builder.Services);
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        var host = builder.Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        return new OrdersApp(host, time);
    }

    /// <summary>
    /// A request of <paramref name="userId"/> in <paramref name="tenantId"/>'s scope (the HTTP edge sets both).
    /// </summary>
    public async Task<T> InTenantAsync<T>(
        string tenantId,
        Func<OrdersDbContext, IServiceProvider, Task<T>> work,
        string userId = "user-42")
    {
        await using var scope = _host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenantId, null));
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(userId);
        return await work(scope.ServiceProvider.GetRequiredService<OrdersDbContext>(), scope.ServiceProvider);
    }

    /// <summary>Work in host scope: no tenant (startup, relay, host maintenance).</summary>
    public async Task<T> InHostScopeAsync<T>(Func<OrdersDbContext, IServiceProvider, Task<T>> work)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<OrdersDbContext>(), scope.ServiceProvider);
    }

    /// <summary>The relay's pass (host scope): every module's outbox to its subscribers.</summary>
    public Task RelayAsync() =>
        _host.Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
    }
}
