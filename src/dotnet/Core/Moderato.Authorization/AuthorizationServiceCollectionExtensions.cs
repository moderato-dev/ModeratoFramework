using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Context;

namespace Moderato.Authorization;

/// <summary>Registers the authorization of system work.</summary>
public static class AuthorizationServiceCollectionExtensions
{
    /// <summary>Lets the system actor of a scope (<c>ICurrentUser.SystemActor</c>: a job, a message handler) pass every
    /// resource check within its tenant, not in another (ADR-0068). <c>AddPermissions</c> calls it.</summary>
    /// <param name="services">The services.</param>
    public static IServiceCollection AddSystemActorAuthorization(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAuthorizationHandler, SystemActorAuthorizationHandler>(
            provider => new SystemActorAuthorizationHandler(provider.GetService<ICurrentUser>())));
        return services;
    }
}
