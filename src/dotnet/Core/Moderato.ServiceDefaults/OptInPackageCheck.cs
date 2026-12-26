using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Moderato.ServiceDefaults;

internal sealed partial class OptInPackageCheck(
    IServiceCollection registrations,
    OptInPackages packages,
    ILogger<OptInPackageCheck> logger
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (packages.All.Count == 0)
            return Task.CompletedTask;

        var registering = registrations.SelectMany(AssembliesOf).ToHashSet();
        foreach (var package in packages.All.Where(package => !registering.Contains(package.Assembly)))
            LineMissing(logger, package.Assembly.GetName().Name, package.Line);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static IEnumerable<Assembly> AssembliesOf(ServiceDescriptor descriptor)
    {
        var (type, instance, factory) = descriptor.IsKeyedService
            ? (descriptor.KeyedImplementationType,
                descriptor.KeyedImplementationInstance,
                (Delegate?)descriptor.KeyedImplementationFactory)
            : (descriptor.ImplementationType, descriptor.ImplementationInstance, descriptor.ImplementationFactory);

        return new[] { descriptor.ServiceType, type, instance?.GetType(), factory?.Method.DeclaringType }
            .OfType<Type>()
            .SelectMany(WithArguments)
            .Select(used => used.Assembly);
    }

    private static IEnumerable<Type> WithArguments(Type type) =>
        [type, .. type.GetGenericArguments().SelectMany(WithArguments)];

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "{Package} is in the app, but its feature is off: add the line {Line}, or remove the package "
            + "(ADR-0063)")]
    private static partial void LineMissing(ILogger logger, string? package, string line);
}
