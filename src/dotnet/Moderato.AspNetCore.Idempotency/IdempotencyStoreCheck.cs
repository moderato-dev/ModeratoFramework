using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.AspNetCore.Endpoints;
using Moderato.Idempotency.Abstractions;

namespace Moderato.AspNetCore.Idempotency;

/// <summary>
/// Fails the start outside Development when an idempotent endpoint of a module (<c>MapModules()</c>) has no store keyed
/// by its module name: it would silently use the default store, whose claim does not commit with the module's changes.
/// Runs after the server started (<see cref="IHostedLifecycleService.StartedAsync"/>), when every endpoint is mapped.
/// </summary>
internal sealed class IdempotencyStoreCheck(
    IServiceProvider services,
    IHostEnvironment environment
) : IHostedLifecycleService
{
    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken)
    {
        if (environment.IsDevelopment()
            || services.GetService<EndpointDataSource>() is not { } endpoints
            || services.GetService<IServiceProviderIsService>() is not IServiceProviderIsKeyedService keyed)
        {
            return Task.CompletedTask;
        }

        var offenders = endpoints.Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IdempotencyKeyMetadata>() is not null
                && endpoint.Metadata.GetMetadata<IdempotencyStoreMetadata>() is null
                && endpoint.Metadata.GetMetadata<ModuleEndpointMetadata>() is { } module
                && !keyed.IsKeyedService(typeof(IIdempotencyStore), module.ModuleName))
            .Select(
                endpoint => $"{Describe(endpoint)} of module "
                    + $"'{endpoint.Metadata.GetRequiredMetadata<ModuleEndpointMetadata>().ModuleName}'")
            .ToList();

        return offenders.Count == 0
            ? Task.CompletedTask
            : throw new InvalidOperationException(
                "Idempotent endpoints of a module need the module's own store, so the key commits with the module's "
                + "changes: "
                + string.Join("; ", offenders)
                + ". Register it in the module's Install, e.g. "
                    + "services.AddEntityFrameworkIdempotency<TDbContext>(Name) "
                + "(Moderato.EntityFrameworkCore.Idempotency). Only in Development the default store is used instead.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static string Describe(Endpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];
        var route = endpoint is RouteEndpoint routeEndpoint ? routeEndpoint.RoutePattern.RawText : endpoint.DisplayName;
        return $"{string.Join(',', methods)} {route}";
    }
}
