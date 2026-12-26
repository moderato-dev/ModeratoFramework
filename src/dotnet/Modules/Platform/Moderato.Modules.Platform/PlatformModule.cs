using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Platform.Api;
using Moderato.Modules.Platform.Application;
using Moderato.Modules.Platform.Contracts;
using Moderato.Modules.Platform.Infrastructure;
using Moderato.Modules.Platform.Infrastructure.Database;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Modules.Platform;

/// <summary>The platform module: what the operators of an app need that belongs to no business module. Today the dead
/// letters of messages and jobs (list, content, replay, discard); later health, backlog and job status. Host scoped,
/// for platform administrators only. Added by the host with
/// <see cref="PlatformModuleHostApplicationBuilderExtensions.AddPlatformModule"/>.</summary>
public sealed class PlatformModule : IFrameworkModule, IModuleWithEndpoints
{
    /// <summary>The module name: schema, messaging, audit, route group (<c>/api/moderato/platform</c>).</summary>
    public const string ModuleName = PlatformTables.Schema;

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;PlatformModule&gt;()</c> instead of
    /// <c>AddPlatformModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(PlatformModuleBuilder))?.ImplementationInstance as PlatformModuleBuilder
            ?? throw new InvalidOperationException(
                "The platform module needs its settings: add it with builder.AddPlatformModule(platform => ...).");

        services.AddDbContext<PlatformDbContext>(settings.Database!);
        services.AddScoped<DeadLetterSources>();
        services.AddScoped<SearchDeadLetters>();
        services.AddScoped<ViewDeadLetterContent>();
        services.AddScoped<ReplayDeadLetter>();
        services.AddScoped<DiscardDeadLetter>();
        services.AddModeratoLocalization(
            localization => localization.AddFrameworkResources(typeof(PlatformModule).Assembly));
        services.AddAuditPolicy(ModuleName, AuditLevel.Full);
        services.AddMessaging(ModuleName, m => m
            .UseEntityFrameworkOutbox<PlatformDbContext>()
            .UseEntityFrameworkAuditing<PlatformDbContext>(_ => { }));
        services.AddPermissions(PlatformPermissions.All);
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGroup("").RequirePlatformUser()
            .Map<SearchDeadLettersEndpoint>()
            .Map<ViewDeadLetterContentEndpoint>()
            .Map<ReplayDeadLetterEndpoint>()
            .Map<DiscardDeadLetterEndpoint>();
}
