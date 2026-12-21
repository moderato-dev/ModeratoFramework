using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context.Tests;

public sealed class AContextPropagator
{
    private sealed class Log
    {
        public List<string> Entries { get; } = [];
    }

    private abstract class RecordingCarrier(
        Log log,
        string name
    ) : IContextCarrier
    {
        public void Capture(IDictionary<string, string> headers) => headers[name] = "captured";

        public virtual IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
        {
            log.Entries.Add($"restore {name}={headers[name]}");
            return new Undo(log, name);
        }

        private sealed class Undo(
            Log log,
            string name
        ) : IDisposable
        {
            public void Dispose() => log.Entries.Add($"dispose {name}");
        }
    }

    private sealed class FirstCarrier(
        Log log
    ) : RecordingCarrier(log, "first");

    private sealed class SecondCarrier(
        Log log
    ) : RecordingCarrier(log, "second");

    private sealed class FailingCarrier(
        Log log
    ) : RecordingCarrier(log, "failing")
    {
        public override IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope) =>
            throw new InvalidOperationException("restore failed");
    }

    [SuppressMessage(
        "Performance",
        "CA1812:Avoid uninstantiated internal classes",
        Justification = "Created by the DI container.")]
    private sealed class TypeRegisteredCarrier(
        Log log
    ) : RecordingCarrier(log, "typed");

    private readonly Log _log = new();

    private ServiceProvider BuildWith(Action<IServiceCollection> carriers)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_log);
        services.AddModeratoContext();
        carriers(services);
        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static void AddFirst(IServiceCollection services) =>
        services.AddContextCarrier(provider => new FirstCarrier(provider.GetRequiredService<Log>()));

    private static void AddSecond(IServiceCollection services) =>
        services.AddContextCarrier(provider => new SecondCarrier(provider.GetRequiredService<Log>()));

    [Fact]
    public void Captures_the_headers_of_every_carrier()
    {
        using var provider = BuildWith(s =>
        {
            AddFirst(s);
            AddSecond(s);
        });
        using var scope = provider.CreateScope();

        var headers = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();

        Assert.Equal("captured", headers["first"]);
        Assert.Equal("captured", headers["second"]);
    }

    [Fact]
    public void Restores_the_carriers_in_registration_order_and_undoes_them_in_reverse()
    {
        using var provider = BuildWith(s =>
        {
            AddFirst(s);
            AddSecond(s);
        });
        using var scope = provider.CreateScope();
        var headers = new Dictionary<string, string> { ["first"] = "1", ["second"] = "2" };

        scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(
            headers,
            scope.ServiceProvider).Dispose();

        Assert.Equal(["restore first=1", "restore second=2", "dispose second", "dispose first"], _log.Entries);
    }

    [Fact]
    public void Undoes_the_restored_carriers_when_a_later_carrier_fails()
    {
        using var provider = BuildWith(s =>
        {
            AddFirst(s);
            s.AddContextCarrier(p => new FailingCarrier(p.GetRequiredService<Log>()));
        });
        using var scope = provider.CreateScope();
        var headers = new Dictionary<string, string> { ["first"] = "1" };

        Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(
                headers,
                scope.ServiceProvider));

        Assert.Equal(["restore first=1", "dispose first"], _log.Entries);
    }

    [Fact]
    public void Undoes_the_restored_carriers_once_when_disposed_twice()
    {
        using var provider = BuildWith(AddFirst);
        using var scope = provider.CreateScope();
        var restored = scope.ServiceProvider.GetRequiredService<IContextPropagator>()
            .Restore(new Dictionary<string, string> { ["first"] = "1" }, scope.ServiceProvider);

        restored.Dispose();
        restored.Dispose();

        Assert.Single(_log.Entries, "dispose first");
    }

    [Fact]
    public void Registers_a_carrier_once_when_it_is_added_twice()
    {
        using var provider = BuildWith(s =>
        {
            AddFirst(s);
            AddFirst(s);
        });
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<IContextPropagator>()
            .Restore(new Dictionary<string, string> { ["first"] = "1" }, scope.ServiceProvider).Dispose();

        Assert.Single(_log.Entries, "restore first=1");
    }

    [Fact]
    public void Creates_a_carrier_registered_by_type_from_the_scope()
    {
        using var provider = BuildWith(
            s => s.AddContextCarrier<TypeRegisteredCarrier>().AddContextCarrier<TypeRegisteredCarrier>());
        using var scope = provider.CreateScope();

        var headers = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();

        Assert.Equal("captured", headers["typed"]);
    }

    [Fact]
    public void Registers_the_built_in_carriers_once_when_added_twice()
    {
        var services = new ServiceCollection();

        services.AddModeratoContext().AddModeratoContext();

        Assert.Equal(3, services.Count(d => d.ServiceType == typeof(IContextCarrier)));
    }
}
