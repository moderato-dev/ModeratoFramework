using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Notifications.Abstractions;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// Stores a connection, with its tenant (the tokens are opaque) and, in the same transaction, the message to the user.
// In a scope of its own, in the tenant of the connection: the request at /connect/authorize has none.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class StartConnection(
    IServiceScopeFactory scopes,
    TimeProvider time
)
{
    public async Task<string> RunAsync(
        string clientId,
        string subject,
        string? tenantId,
        ImmutableArray<string> granted,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        if (TenantId.TryParse(tenantId, null, out var tenant))
            services.GetService<TenantContextAccessor>()?.Set(tenant);

        var applications = services.GetRequiredService<IOpenIddictApplicationManager>();
        var authorizations = services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var application = (await applications.FindByClientIdAsync(clientId, ct))!;
        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = await applications.GetIdAsync(application, ct),
            CreationDate = time.GetUtcNow(),
            Status = Statuses.Valid,
            Subject = subject,
            Type = AuthorizationTypes.AdHoc,
        };
        descriptor.Scopes.UnionWith(granted);
        ConnectionTenants.Set(descriptor.Properties, tenantId);

        if (services.GetKeyedService<INotifications>(AuthorizationServerModule.ModuleName) is { } notifications
            && !await IsConnectedAsync(services, clientId, subject, tenantId, ct))
        {
            var name = await applications.GetDisplayNameAsync(application, ct) ?? clientId;
            notifications.To(subject).Send(new ApplicationConnectedNotification(name, clientId)).Queue();
        }

        return (await authorizations.GetIdAsync(await authorizations.CreateAsync(descriptor, ct), ct))!;
    }

    private static async Task<bool> IsConnectedAsync(
        IServiceProvider services,
        string clientId,
        string subject,
        string? tenantId,
        CancellationToken ct)
    {
        var stored = await services.GetRequiredService<AuthorizationServerDbContext>()
            .Set<OpenIddictEntityFrameworkCoreAuthorization<Guid>>()
            .AsNoTracking()
            .Where(row => row.Subject == subject
                && row.Application!.ClientId == clientId
                && row.Status == Statuses.Valid
                && row.Type == AuthorizationTypes.AdHoc)
            .ToListAsync(ct);
        return stored.Exists(row => ConnectionTenants.Of(row) == tenantId);
    }
}
