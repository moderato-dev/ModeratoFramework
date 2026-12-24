using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context.Tests;

public sealed class PropagatingTheOrigin : IDisposable
{
    private static readonly WorkOrigin Origin = new()
    {
        Application = "assistant",
        Channel = WorkChannels.Mcp,
        SessionId = "session-1",
        UnitId = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47"),
        ActingForUserId = "user-7",
    };

    private readonly ServiceProvider _provider = new ServiceCollection().AddModeratoContext().BuildServiceProvider(
        validateScopes: true);

    public void Dispose() => _provider.Dispose();

    [Fact]
    public void Carries_the_whole_origin_into_the_new_scope()
    {
        using var from = _provider.CreateScope();
        from.ServiceProvider.GetRequiredService<CurrentOriginAccessor>().Set(Origin);
        var headers = from.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();
        using var to = _provider.CreateScope();

        using var restored = to.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(
            headers,
            to.ServiceProvider);

        Assert.Equal(Origin, to.ServiceProvider.GetRequiredService<ICurrentOrigin>().Origin);
    }

    [Fact]
    public void Carries_nothing_for_system_work()
    {
        using var scope = _provider.CreateScope();

        var headers = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();

        Assert.DoesNotContain(headers.Keys, key => key.StartsWith("origin-", StringComparison.Ordinal));
        Assert.Equal(WorkOrigin.None, scope.ServiceProvider.GetRequiredService<ICurrentOrigin>().Origin);
    }
}
