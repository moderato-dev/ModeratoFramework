using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.MultiTenancy.Primitives;
using Moderato.StronglyTypedValues;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Example;

/// <summary>The module's registration (<c>AddBankingDatabase</c>) on a test database.</summary>
public sealed class BankingDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    private ServiceProvider? _services;

    public AsyncServiceScope CreateScope(TenantId? tenantId)
    {
        _services ??= AddBankingDatabase(new ServiceCollection(), Database.ConnectionString).BuildServiceProvider(
            validateScopes: true);
        var scope = _services.CreateAsyncScope();
        if (tenantId is { } tenant)
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant);
        return scope;
    }

    private static IServiceCollection AddBankingDatabase(IServiceCollection services, string connectionString)
    {
        services.AddModeratoMultiTenancy();                   // host
        // module Install: services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog)
        services.AddStronglyTypedValues(TestsStronglyTypedValues.Catalog);
        services.AddDbContext<BankingDbContext>(options => options
            .UseSqlServer(connectionString)
            .UseTenantIsolation());
        services.AddScoped<CustomerAccountsRepository>();
        return services;
    }

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var services = AddBankingDatabase(new ServiceCollection(), connectionString).BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankingDbContext>().Database.EnsureCreatedAsync(
            cancellationToken);
    }

    protected override async ValueTask DisposeAsyncCore()
    {
        if (_services is not null)
            await _services.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
