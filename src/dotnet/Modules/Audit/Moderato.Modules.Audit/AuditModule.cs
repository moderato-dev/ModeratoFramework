using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Audit.Api;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Infrastructure;
using Moderato.Modules.Audit.Infrastructure.Database;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Audit;

/// <summary>
/// The central audit module (ADR-0004): receives every audited module's records through messaging, stores each once in
/// its own schema, and answers <c>QUERY /api/moderato/audit/records</c>. Added by the host with
/// <see cref="AuditModuleHostApplicationBuilderExtensions.AddAuditModule"/>.
/// </summary>
public sealed class AuditModule : IFrameworkModule, IModuleWithEndpoints
{
    /// <summary>
    /// The module name: schema, messaging, route group (<c>/api/moderato/audit</c>, a framework module).
    /// </summary>
    public const string ModuleName = AuditTables.Schema;

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;AuditModule&gt;()</c> instead of
    /// <c>AddAuditModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(AuditModuleBuilder))?.ImplementationInstance as AuditModuleBuilder
            ?? throw new InvalidOperationException(
                "The audit module needs the list of audited modules: add it with builder.AddAuditModule(audit => "
                + "audit.AuditedModules(...).UseSqlServer(...)).");

        services.AddDbContext<AuditDbContext>(settings.Database!);
        services.TryAddScoped<IAuditRecordStore, AuditRecordStore>();
        services.TryAddScoped(
            provider => new StoreAuditRecord(
                provider.GetRequiredService<IAuditRecordStore>(),
                provider.GetService<ITenantContext>()));
        services.TryAddScoped<IAuditRecordReadStore>(
            provider => new AuditRecordReadStore(
                provider.GetRequiredService<AuditDbContext>(),
                provider.GetService<ITenantContext>()));
        services.TryAddScoped(
            provider => new AuditRightsReader(
                provider.GetRequiredService<AuditedModules>(),
                provider.GetRequiredService<IOptions<PermissionOptions>>(),
                provider.GetRequiredService<IUnitAccess>(),
                provider.GetService<IUnitTree>()));
        services.TryAddScoped(
            provider => new AuditNames(provider.GetService<IUserNames>(), provider.GetService<IUnitTree>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAuthorizationHandler, AuditRightHandler>());
        services.AddMessaging(ModuleName, m =>
        {
            foreach (var module in settings.Modules)
            {
                m.SubscribesAs<AuditRecordedIntegrationEvent, StoreAuditRecord>(
                    AuditRecordedIntegrationEvent.MessageTypeOf(module));
            }

            m.UseEntityFrameworkOutbox<AuditDbContext>();
        });
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AuditPeriods>();
        services.AddHostedService(provider => provider.GetRequiredService<AuditPeriods>());
        services.AddSingleton(new AuditedModules(settings.Modules));
        services.AddPermissions(AuditRights.Permissions(settings.Modules));
        if (settings.HasPlatformSecurityEvents)
            services.AddPermissions([AuditPermissions.PlatformSecurityRead]);
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var settings = app.ServiceProvider.GetRequiredService<AuditModuleBuilder>();
        app.Map<SearchAuditRecordsEndpoint>();
        app.Map<GetAuditScopeTreeEndpoint>();
        app.Map<GetAuditAccessEndpoint>();
        app.Map<SearchAuditUnitsEndpoint>();
        app.Map<SearchAuditUsersEndpoint>();
        if (settings.HasPlatformSecurityEvents)
            app.Map<SearchPlatformSecurityEventsEndpoint>();
        if (settings.HasOwnSecurityEvents)
            app.Map<SearchOwnSecurityEventsEndpoint>();
    }
}
