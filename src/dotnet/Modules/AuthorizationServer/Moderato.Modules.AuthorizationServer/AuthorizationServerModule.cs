using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using Moderato.Modules.AuthorizationServer.Management;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Notifications;
using Moderato.Notifications.Messaging;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The module of the authorization server: the endpoints behind the applications screen and the account page.
/// Added by <see cref="AuthorizationServerModuleHostApplicationBuilderExtensions.AddAuthorizationServerModule"/>.
/// </summary>
public sealed class AuthorizationServerModule : IFrameworkModule, IModuleWithEndpoints
{
    /// <summary>The module name: messaging and route group (<c>/api/moderato/authorization-server</c>).</summary>
    public const string ModuleName = "authorizationServer";

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;AuthorizationServerModule&gt;()</c>
    /// instead of <c>AddAuthorizationServerModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(AuthorizationServerModuleBuilder))?.ImplementationInstance
            as AuthorizationServerModuleBuilder
            ?? throw new InvalidOperationException(
                "The authorization server needs its settings: add it with "
                + "builder.AddAuthorizationServerModule(server => ...).");

        services.AddModeratoCurrentUser();
        services.AddModeratoAuditing();
        services.AddModeratoLocalization(
            localization => localization.AddFrameworkResources(typeof(AuthorizationServerModule).Assembly));
        services.AddScoped<AdminScopes>();
        services.AddScoped<OwnerNames>();
        services.AddScoped<UnitsOfKeys>();
        services.AddScoped<ManageConnections>();
        services.AddScoped<ManagePersonalKeys>();
        services.AddScoped<ManageMcpClients>();
        var isTelling = settings.ConnectionNotice == NewConnectionNotice.Notification;
        if (isTelling)
            services.AddNotificationType<ApplicationConnectedNotification>();
        services.AddMessaging(ModuleName, m =>
        {
            // Who connected, ended or revoked what is a security event; no row of this module is audited itself.
            m.UseEntityFrameworkOutbox<AuthorizationServerDbContext>()
                .UseEntityFrameworkAuditing<AuthorizationServerDbContext>(_ => { });
            if (isTelling)
                m.UseNotifications<AuthorizationServerModule>();
        });
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Map<AccountEndpoints>()
            .Map<PlatformAdminEndpoints>();
        if (AdminScopes.HasTenants(app.ServiceProvider))
            app.Map<TenantAdminEndpoints>();
    }
}
