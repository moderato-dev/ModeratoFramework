using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;

namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>A module of an app without tenants.</summary>
public sealed class SingleTenantModule : IModule, IModuleWithEndpoints
{
    public string Name => "singleTenant";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ReceivedNotifications>();
        services.AddMessaging(Name, messaging => messaging
            .On<PartnerNotified>().HandleWith<RecordWithoutTenant>()
            .UseInMemoryStores());
    }

    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGet("/who", (HttpContext http) => http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value)
            .RequireAuthorization();
}

public sealed class RecordWithoutTenant(
    ReceivedNotifications received
) : IIntegrationEventHandler<PartnerNotified>
{
    public Task<MessageOutcome> HandleAsync(
        PartnerNotified integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        received.Add(integrationEvent.Reference, tenant: null);
        return Task.FromResult(MessageOutcome.Handled);
    }
}
