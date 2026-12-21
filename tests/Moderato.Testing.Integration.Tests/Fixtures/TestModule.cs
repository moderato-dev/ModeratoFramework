using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>A module without an app: its own endpoints, an outbound client and a clock reader.</summary>
public sealed class TestModule : IModule, IModuleWithEndpoints
{
    public const string PartnerClient = "test-module-partner";

    public string Name => "testModule";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient(PartnerClient, client => client.BaseAddress = new Uri("https://partner.example.com/"));
        services.AddSingleton<StopRecorder>();
        services.AddHostedService<RecordingHostedService>();
        services.AddSingleton<ReceivedNotifications>();
        services.AddMessaging(Name, messaging => messaging
            .Publishes<TestModuleThingHappened>()
            .On<PartnerNotified>().HandleWith<RecordNotification>()
            .UseInMemoryStores());
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/who", (ITenantContext tenant, HttpContext http) =>
            $"{http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value}@{tenant.TenantId}")
                .RequireAuthorization();
        app.MapGet("/time", (TimeProvider time) => time.GetUtcNow());
    }
}

/// <summary>Tells whether the host stopped its hosted services.</summary>
public sealed class StopRecorder
{
    public bool IsStopped { get; set; }
}

public sealed class RecordingHostedService(
    StopRecorder recorder
) : Microsoft.Extensions.Hosting.IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken)
    {
        recorder.IsStopped = true;
        return Task.CompletedTask;
    }
}

/// <summary>A second module for a subset host.</summary>
public sealed class OtherTestModule : IModule, IModuleWithEndpoints
{
    public string Name => "otherTestModule";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder app) => app.MapGet("/ping", () => "pong");
}

/// <summary>A port only the app's host would give.</summary>
public interface IMissingPort
{
    void Ping();
}

/// <summary>A module that needs a service no host gives.</summary>
public sealed class NeedyModule : IModule
{
    public string Name => "needy";

    public void Install(IServiceCollection services, IConfiguration configuration) =>
        services.AddScoped<NeedsPort>();
}

public sealed class NeedsPort(
    IMissingPort port
)
{
    public IMissingPort Port { get; } = port;
}

/// <summary>Published by another module (the partner): the test module subscribes to it.</summary>
public sealed record PartnerNotified(string Reference) : IIntegrationEvent<PartnerNotified>
{
    public static string MessageType => "partner.notified.v1";
}

/// <summary>Published by the test module.</summary>
public sealed record TestModuleThingHappened(string Reference) : IIntegrationEvent<TestModuleThingHappened>
{
    public static string MessageType => "testModule.thing-happened.v1";
}

/// <summary>What the subscription saw: the reference and the tenant it ran in.</summary>
public sealed class ReceivedNotifications
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<(string Reference, string? Tenant)> _received =
        new();

    public IReadOnlyCollection<(string Reference, string? Tenant)> All => _received;

    public void Add(string reference, string? tenant) => _received.Enqueue((reference, tenant));
}

public sealed class RecordNotification(
    ReceivedNotifications received,
    ITenantContext tenant
) : IIntegrationEventHandler<PartnerNotified>
{
    public Task<MessageOutcome> HandleAsync(
        PartnerNotified integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        received.Add(integrationEvent.Reference, tenant.TenantId?.ToString());
        return Task.FromResult(MessageOutcome.Handled);
    }
}
