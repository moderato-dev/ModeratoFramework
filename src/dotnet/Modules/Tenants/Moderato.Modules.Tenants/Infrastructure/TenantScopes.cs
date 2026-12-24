using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Modules.Tenants.Application;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Tenants.Infrastructure;

internal sealed class TenantScopes(
    IServiceScopeFactory scopes,
    IServiceProvider services
) : ITenantScopes
{
    public AsyncServiceScope Open(TenantInfo tenant)
    {
        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant);
        if (services.GetService<ICurrentUser>() is { UserId: { } userId } user)
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(userId, user.Principal);
        return scope;
    }
}
