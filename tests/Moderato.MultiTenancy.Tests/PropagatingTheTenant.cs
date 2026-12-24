using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Tests;

public sealed class PropagatingTheTenant : IDisposable
{
    private readonly ServiceProvider _provider = new ServiceCollection().AddModeratoMultiTenancy().BuildServiceProvider(
        validateScopes: true);

    public void Dispose() => _provider.Dispose();

    private static IContextPropagator PropagatorOf(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<IContextPropagator>();

    [Fact]
    public void Captures_the_tenant_of_the_scope()
    {
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TestTenants.Acme, null));

        var headers = PropagatorOf(scope).Capture();

        Assert.Equal(TestTenants.Acme, headers[ContextHeaders.TenantId]);
    }

    [Fact]
    public void Captures_no_tenant_in_host_scope()
    {
        using var scope = _provider.CreateScope();

        var headers = PropagatorOf(scope).Capture();

        Assert.False(headers.ContainsKey(ContextHeaders.TenantId));
    }

    [Fact]
    public void Restores_the_tenant_into_the_new_scope()
    {
        using var scope = _provider.CreateScope();

        using var restored = PropagatorOf(scope)
            .Restore(
                new Dictionary<string, string> { [ContextHeaders.TenantId] = TestTenants.Acme },
                scope.ServiceProvider);

        Assert.Equal(
            TenantId.Parse(TestTenants.Acme, null),
            scope.ServiceProvider.GetRequiredService<ITenantContext>().TenantId);
    }

    [Fact]
    public void Restores_host_scope_without_a_tenant_header()
    {
        using var scope = _provider.CreateScope();

        using var restored = PropagatorOf(scope).Restore(new Dictionary<string, string>(), scope.ServiceProvider);

        Assert.True(scope.ServiceProvider.GetRequiredService<ITenantContext>().IsHostScope);
    }

    [Fact]
    public void Refuses_an_invalid_tenant_header()
    {
        using var scope = _provider.CreateScope();

        Assert.Throws<FormatException>(() => PropagatorOf(scope)
            .Restore(new Dictionary<string, string> { [ContextHeaders.TenantId] = "ACME" }, scope.ServiceProvider));
    }

    [Fact]
    public void Carries_the_tenant_after_the_trace_context_culture_user_and_origin()
    {
        var services = new ServiceCollection().AddModeratoMultiTenancy();

        var carriers = services.Where(d => d.ServiceType == typeof(IContextCarrier)).ToList();

        Assert.Equal(5, carriers.Count);
        Assert.Equal("TenantContextCarrier", carriers[^1].ImplementationFactory?.Method.ReturnType.Name);
    }
}
