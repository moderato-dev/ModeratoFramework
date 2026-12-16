using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using ModeratoModule.Application.Contracts;
using ModeratoModule.Domain.Shared;
using ModeratoModule.Infrastructure.Database;
//#if (hasIntegration)
using ModeratoModule.Infrastructure.ModeratoIntegration;
//#endif

namespace ModeratoModule.Module;

/// <summary>The ModeratoModule module. Host: <c>builder.AddModule&lt;ModeratoModuleModule&gt;()</c>.</summary>
public sealed class ModeratoModuleModule : IModule, IModuleWithEndpoints
{
    /// <inheritdoc />
    public string Name => ModeratoModuleNames.Module;

    /// <inheritdoc />
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        // services.AddStronglyTypedIds(ModeratoModuleStronglyTypedIds.Catalog);   // once the module has a [StronglyTypedId] type (add using Moderato.Ids): route values, JSON, EF Core
        services.AddPermissions(ModeratoModulePermissions.All);
        services.AddModeratoLocalization(localization => localization.AddResources(ModeratoModuleMessages.Assembly, ModeratoModuleMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full);

        services.AddModeratoModuleDatabase(configuration);
//#if (hasIntegration)
        services.AddModeratoIntegration();
//#endif
        // Handlers: one AddScoped per use case.

        services.AddMessaging(Name, messaging => messaging
            // .Publishes<SomethingHappenedIntegrationEvent>(ModeratoModuleMessageTypes.SomethingHappened)
            // .Handles<SomethingHappened, PublishSomethingHappened>()
            .UseModeratoModuleDatabase());
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // Endpoints: one Map per use case, e.g. app.Map<OpenAccountEndpoint>();
    }
}
